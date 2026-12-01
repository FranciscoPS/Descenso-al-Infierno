#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DescensoCartas3D;
using DescensoCartas3D.Combat;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class PerformanceProbe : MonoBehaviour
{
    public static Action<bool> Finished;
    public bool OnlyGlassCannon;
    public bool OnlyRewards;
    public bool OnlyPlayerRules;
    private readonly Stack<IEnumerator> routines = new Stack<IEnumerator>();
    private FramePacingGovernor governor;
    private CombatController controller;
    private CombatFeedbackVfx feedback;
    private int errors;
    private void Start()
    {
        Application.logMessageReceived += OnLog;
        routines.Push(Run());
    }
    private void OnLog(string text, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
    }
    private void Update()
    {
        try
        {
            while (routines.Count > 0)
            {
                IEnumerator routine = routines.Peek();
                if (!routine.MoveNext()) { routines.Pop(); continue; }
                if (routine.Current is IEnumerator nested) { routines.Push(nested); continue; }
                return;
            }
            enabled = false;
            Require(errors == 0, "Runtime logged errors: " + errors);
            Debug.Log("[PerformanceProbe] ALL PASS");
            Finished?.Invoke(true);
        }
        catch (Exception exception)
        {
            enabled = false;
            Debug.LogException(exception);
            Finished?.Invoke(false);
        }
    }
    private IEnumerator Run()
    {
        // The budgets below are the defaults of Options (60/30/15, no VSync): measure with them even if this
        // Editor saved other options in its PlayerPrefs.
        DescensoCartas3D.Menus.GameSettings.SetForSession(DescensoCartas3D.Menus.GameSettingsData.Defaults);
        governor = Object.FindAnyObjectByType<FramePacingGovernor>();
        Require(governor != null, "Missing pacing governor");
        Require(Object.FindAnyObjectByType<GamePerformanceDiagnostics>() == null, "Diagnostics must be opt-in");
        governor.SendMessage("OnApplicationFocus", true);
        if (OnlyPlayerRules)
        {
            OverhealValidation.Run();
            yield return SetupCombat();
            yield return ValidateOverhealPresentation();
            yield return ValidateBootsAfterAction();
            yield break;
        }
        if (OnlyRewards)
        {
            yield return SetupCombat();
            yield return ValidateRewardAfterSlotRegeneration();
            yield break;
        }
        if (OnlyGlassCannon)
        {
            yield return SetupCombat();
            yield return ValidateGlassCannon();
            yield break;
        }
        yield return Delay(2f);
        PerformanceFrameBudget.Reset();
        yield return Delay(0.3f);
        yield return Measure("idle", 30);
        PerformanceFrameBudget.RequestFullRate(4f);
        yield return Delay(0.3f);
        yield return Measure("active", 60);
        governor.SendMessage("OnApplicationFocus", false);
        yield return Delay(0.3f);
        yield return Measure("background", 15);
        governor.SendMessage("OnApplicationFocus", true);
        governor.SendMessage("OnApplicationPause", true);
        yield return Delay(0.3f);
        Require(Application.targetFrameRate == 15, "Pause budget");
        governor.SendMessage("OnApplicationPause", false);
        yield return null;
        Require(Application.targetFrameRate == 60, "Resume must wake to full rate");
        // Exercise the safety fallback with a synthetic ignored-VSync measurement.
        var privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(FramePacingGovernor).GetField("_measurementStarted", privateFields).SetValue(governor, Time.realtimeSinceStartup - 2f);
        typeof(FramePacingGovernor).GetField("_measurementFrames", privateFields).SetValue(governor, 1000);
        QualitySettings.vSyncCount = 4;
        typeof(FramePacingGovernor).GetMethod("CheckEffectiveFrameRate", privateFields).Invoke(governor, new object[] { Time.realtimeSinceStartup });
        Require(QualitySettings.vSyncCount == 0 && Application.targetFrameRate == 60, "Ignored VSync must fall back to software");
        Debug.Log("[PerformanceProbe] Ignored-VSync safety fallback PASS");
        ValidateBuffers();
        yield return ValidateVisuals();
        yield return SetupCombat();
        HeroCombatantState hero = controller.Session.Heroes[0];
        Method("BindLock").Invoke(feedback, new object[] { hero, true });
        yield return Delay(2f);
        yield return Measure("persistent-chain", 30);
        Capture("persistent-chain");
        Method("BreakLock").Invoke(feedback, new object[] { hero, true });
        yield return Delay(0.2f);
        Require(Application.targetFrameRate == 60, "Breaking a chain must animate at full rate");
        yield return Delay(2f);
        yield return Measure("chain-cleared", 30);
        controller.ChooseBasicAttack();
        PendingRoll pending = controller.Session.PendingRoll;
        Require(pending != null, "Attack must produce a physical roll");
        float deadline = Time.realtimeSinceStartup + 40f;
        bool capturedDice = false;
        while (!pending.Roll.IsResolved || controller.IsPresentationBusy)
        {
            Require(Time.realtimeSinceStartup < deadline, "Dice presentation timeout");
            if (!capturedDice && Time.realtimeSinceStartup > deadline - 38f)
            {
                Capture("physical-dice");
                capturedDice = true;
            }
            yield return null;
        }
        Require(pending.Roll.Total > 0, "Physical roll result");
        controller.ConfirmRoll();
        yield return Delay(0.15f);
        Capture("windup");
        yield return WaitForCombat();
        Debug.Log("[PerformanceProbe] Physical attack, dice, VFX impact and result PASS");
        yield return Measure("post-impact", 30);
        yield return ValidateGlassCannon();
        yield return ValidateTenDice();
        yield return ValidateDiceRetry();
    }
    private IEnumerator Measure(string label, int expected)
    {
        float start = Time.realtimeSinceStartup;
        int frames = 0;
        while (Time.realtimeSinceStartup - start < 2f) { frames++; yield return null; }
        float rate = frames / (Time.realtimeSinceStartup - start);
        Debug.Log($"[PerformanceProbe] {label} updateHz={rate:F2} target={Application.targetFrameRate} vSync={QualitySettings.vSyncCount}");
        Require(Application.targetFrameRate == expected, label + " wrong configured budget");
        Require(rate <= expected * 1.20f, label + " actual rate exceeds budget");
        // Headless Editor scheduling may run slower; the performance invariant is the upper bound.
    }
    private void ValidateBuffers()
    {
        var buffer = new VfxQuadBuffer();
        buffer.Sprite(VfxTexture.Dot, true, Vector2.zero, 10, Color.white);
        buffer.Sprite(VfxTexture.Link, false, Vector2.one, 12, Color.red);
        buffer.Sprite(VfxTexture.Dot, true, Vector2.one, 0, Color.white);
        Require(buffer.GetLayer(VfxTexture.Dot, true).Count == 1, "Invisible particles must be rejected");
        Require(buffer.GetLayer(VfxTexture.Link, false).Count == 1 && buffer.GetLayer(VfxTexture.Link, true) == null, "Layer routing");
        var go = new GameObject("GeometryProbe", typeof(RectTransform), typeof(CanvasRenderer), typeof(CombatVfxGraphic));
        var graphic = go.GetComponent<CombatVfxGraphic>();
        graphic.Buffer = buffer;
        graphic.ConfigureLayer(VfxTexture.Dot, true);
        int dirty = 0;
        graphic.RegisterDirtyVerticesCallback(() => dirty++);
        graphic.RefreshGeometry();
        buffer.Clear();
        graphic.RefreshGeometry();
        int before = dirty;
        graphic.RefreshGeometry();
        Require(before == 2 && dirty == before, "Empty layers should clear once and stop rebuilding");
        Object.Destroy(go);
        Debug.Log("[PerformanceProbe] VFX routing, invisible particles and empty-layer invalidation PASS");
    }
    private IEnumerator ValidateVisuals()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var fx = CombatantVisualFx.Ensure(go.transform);
        fx.SetTint(Color.red, 0.8f, 0.05f);
        yield return Delay(0.2f);
        fx.Flash(Color.white, 0.1f);
        fx.Hop(0.2f, 0.1f);
        yield return Delay(0.3f);
        Require(go.transform.position.sqrMagnitude < 0.0001f, "Reaction must restore pose");
        fx.ResetAll();
        Object.Destroy(go);
        Debug.Log("[PerformanceProbe] Tint, flash and motion restore PASS");
    }
    private IEnumerator SetupCombat()
    {
        controller = Object.FindAnyObjectByType<CombatController>();
        feedback = controller.GetComponent<CombatFeedbackVfx>();
        BoardManager3D board = Object.FindAnyObjectByType<BoardManager3D>();
        Card3D[] cards = Object.FindObjectsByType<Card3D>(FindObjectsSortMode.None).OrderBy(c => c.CardKey).ToArray();
        for (int i = 0; i < 3; i++)
        {
            Require(board.TryPlace(cards[i], board.Slots[i]), "Card placement");
            cards[i].SetTargetImmediate(board.Slots[i].PlacePoint, board.Slots[i].PlaceRotation);
        }
        Object.FindAnyObjectByType<ReadyController>().SendMessage("OnReadyPressed");
        yield return WaitForCombat();
    }
    private IEnumerator WaitForCombat()
    {
        float deadline = Time.realtimeSinceStartup + 50f;
        while (controller.IsPresentationBusy || controller.Session.Phase == CombatPhase.ItemReward)
        {
            if (!controller.IsPresentationBusy && controller.Session.Phase == CombatPhase.ItemReward)
                controller.AcceptItemReward(0);
            Require(Time.realtimeSinceStartup < deadline, "Combat presentation timeout");
            yield return null;
        }
        yield return Delay(1f);
    }
    private IEnumerator ValidateOverhealPresentation()
    {
        Card3D card = controller.CurrentHeroCard;
        HeroCombatantState original = controller.Session.CurrentHero;
        CombatCardStatusUI status = controller.GetStatusView(original);
        HeroCombatantState hero = OverhealValidation.Hero("Sobrecuración");
        status.Configure(card, hero, null);
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var green = (Image)typeof(CombatCardStatusUI).GetField("healthFill", fields).GetValue(status);
        var ghost = (Image)typeof(CombatCardStatusUI).GetField("_ghostFill", fields).GetValue(status);
        var label = (Text)typeof(CombatCardStatusUI).GetField("healthText", fields).GetValue(status);
        // Heal -> more heal -> damage still above max -> damage below max -> heal above again.
        int[] changes = { 18, 6, -10, -20, 12 };
        int[] totals = { 30, 36, 26, 6, 18 };
        for (int i = 0; i < changes.Length; i++)
        {
            if (changes[i] > 0) DamageResolver.Heal(hero, changes[i]);
            else DamageResolver.Apply(hero, -changes[i], DamageType.Normal);
            status.SendMessage("Refresh");
            float deadline = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < deadline)
            {
                Require(green.rectTransform.anchorMax.x >= 0f && green.rectTransform.anchorMax.x <= 1f,
                    "Green bar overflow during animation");
                Require(ghost == null || (ghost.rectTransform.anchorMax.x >= 0f && ghost.rectTransform.anchorMax.x <= 1f),
                    "Ghost bar overflow during animation");
                yield return null;
            }
            Require(label.text == totals[i] + "/12", "Plate must show real health over the unchanged base maximum: " + label.text);
            float ratio = Mathf.Min(1f, totals[i] / 12f);
            Require(Mathf.Abs(green.rectTransform.anchorMax.x - ratio) < 0.001f, "Wrong bar fill after health transition");
            if (ratio == 1f) Require(green.color.g > green.color.r && green.color.g > green.color.b, "Overheal bar must stay green");
            if (i == 0) Capture("overheal-30-of-12");
        }
        status.Configure(card, original, controller);
        Debug.Log("[PerformanceProbe] 30/12 plate, repeated healing, damage above/below maximum and bounded green/ghost animation PASS");
    }

    private IEnumerator ValidateBootsAfterAction()
    {
        CombatSession session = controller.Session;
        HeroCombatantState hero = session.CurrentHero;
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var inventory = (CombatInventory)typeof(CombatSession).GetField("_inventory", fields).GetValue(session);
        inventory.Add(CombatItemKind.LightBoots, 1);
        yield return MoveCurrentCard();
        Require(hero.HasMovedThisTurn && !session.CanCurrentHeroMove, "Fixture must spend the normal move");
        controller.ChooseBasicAttack();
        PendingRoll pending = session.PendingRoll;
        Require(pending != null && session.CompletePhysicalRoll(pending, pending.Roll.Revision,
            Enumerable.Repeat(1, pending.Roll.Spec.Count).ToArray()), "Resolve fixture attack");
        Require(session.ConfirmPendingRoll().Succeeded, "Accept fixture attack");
        yield return WaitForCombat();
        Require(session.Phase == CombatPhase.PostAction, "Attack must finish before using boots");
        var hand = controller.GetComponent<CombatItemHandUI>();
        var cards = (List<CombatItemCardUI>)typeof(CombatItemHandUI).GetField("_cards", fields).GetValue(hand);
        CombatItemCardUI boots = cards.First(c => c.gameObject.activeInHierarchy && c.Kind == CombatItemKind.LightBoots);
        boots.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left });
        Require(session.PendingItemConfirmation == CombatItemKind.LightBoots, "Boots card must be clickable after attacking");
        Capture("boots-after-attack");
        var confirmation = controller.GetComponent<CombatItemConfirmationUI>();
        ((Button)typeof(CombatItemConfirmationUI).GetField("confirmButton", fields).GetValue(confirmation)).onClick.Invoke();
        var targets = (List<Button>)typeof(CombatItemHandUI).GetField("_targetButtons", fields).GetValue(hand);
        targets.Single(b => b.gameObject.activeInHierarchy && b.interactable).onClick.Invoke();
        yield return WaitForCombat();
        Require(session.Phase == CombatPhase.PostAction && hero.BonusMoves == 1 && controller.CanMoveActiveCard,
            "Boots must make movement available after the primary action");
        Require(!controller.CanAttack(controller.CurrentHeroCard, out _) && !controller.CanUseAbility(controller.CurrentHeroCard, out _),
            "Boots must not grant another primary action");
        yield return MoveCurrentCard();
        Require(session.Phase == CombatPhase.PostAction && hero.BonusMoves == 0 && !controller.CanMoveActiveCard,
            "Extra movement must be consumed without changing the phase");
        ((Button)typeof(CombatItemHandUI).GetField("contextButton", fields).GetValue(hand)).onClick.Invoke();
        yield return WaitForCombat();
        Require(session.CurrentHero != hero && controller.CanChoosePrimaryAction, "End turn after using the boots");
        Debug.Log("[PerformanceProbe] Move -> attack -> boots card/confirmation/target -> extra board move -> end turn PASS");
    }

    private IEnumerator MoveCurrentCard()
    {
        Card3D card = controller.CurrentHeroCard;
        BoardManager3D board = Object.FindAnyObjectByType<BoardManager3D>();
        BoardSlot destination = board.Slots.First(s => !s.IsOccupied && !controller.TryGetSlotEffect(s, out _));
        controller.ChooseMove();
        Require(controller.Session.Phase == CombatPhase.Movement, "Real board movement");
        // Commit through the interaction layer, which publishes PlacementCommitted to the session.
        Object.FindAnyObjectByType<TableInteractionController>().SendMessage("Commit", destination);
        Require(card.Slot == destination, "Interaction must place the card in the destination");
        yield return WaitForCombat();
        Require(controller.Session.Phase != CombatPhase.Movement, "Board placement must complete session movement");
    }

    private IEnumerator ValidateRewardAfterSlotRegeneration()
    {
        CombatSession session = controller.Session;
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var spatial = (BoardCombatAdapter)typeof(CombatController).GetField("_spatial", fields).GetValue(controller);
        spatial.ClearEffects(); // Model grids whose special effects have already been consumed.
        typeof(CombatSession).GetProperty("Round").SetValue(session, 4);
        int spawned = 0;
        spatial.SlotEffectSpawned += (_, __) => spawned++;
        // Cross all four reward thresholds and the boss transformation through real session events.
        // An accepted roll opens queued rewards, just as the attack that crossed the thresholds does.
        controller.ChooseBasicAttack();
        PendingRoll pending = session.PendingRoll;
        Require(pending != null, "Reward fixture needs an attack");
        session.ApplyDamage(session.CurrentHero, session.Boss, session.Boss.Health - 21, DamageType.Normal);
        Require(session.CompletePhysicalRoll(pending, pending.Roll.Revision,
            Enumerable.Repeat(1, pending.Roll.Spec.Count).ToArray()), "Complete reward fixture roll");
        Require(session.ConfirmPendingRoll().Succeeded, "Accept reward fixture roll");
        Require(session.Phase == CombatPhase.ItemReward, "Reward threshold must open the offer");
        float deadline = Time.realtimeSinceStartup + 80f;
        do
        {
            Require(Time.realtimeSinceStartup < deadline, "Reward/slot feedback never finished");
            yield return null;
        } while (controller.IsPresentationBusy || spawned == 0);
        // Let the completion notification run without issuing another command or refreshing the UI.
        yield return Delay(0.2f);
        var offerUI = controller.GetComponent<CombatItemOfferUI>();
        var root = (RectTransform)typeof(CombatItemOfferUI).GetField("root", fields).GetValue(offerUI);
        Require(root.gameObject.activeInHierarchy, "Completed slot spawns must reveal the reward automatically");
        string banner = controller.GetComponent<CombatPhaseBannerUI>().GetType()
            .GetField("instructionText", fields).GetValue(controller.GetComponent<CombatPhaseBannerUI>()) is Text text
            ? text.text : string.Empty;
        Require(!banner.Contains("Resolviendo"), "Banner must leave the resolving state");
        Capture("reward-after-slot-regeneration");
        int rewards = 0;
        while (session.Phase == CombatPhase.ItemReward)
        {
            Require(++rewards <= 4 && root.gameObject.activeInHierarchy, "Sequential milestone offer missing");
            Require(session.ActiveRewardOffer.ThresholdPercent == 100 - rewards * 20,
                "Rewards must be offered in order at 80%, 60%, 40% and 20%");
            var card = root.GetComponentInChildren<CombatItemCardUI>();
            offerUI.SendMessage("OnCardClicked", card);
            var confirm = (Button)typeof(CombatItemOfferUI).GetField("confirmButton", fields).GetValue(offerUI);
            Require(confirm.interactable, "Selected reward cannot be confirmed");
            confirm.onClick.Invoke();
            yield return null;
        }
        Require(rewards == 4 && session.Phase == CombatPhase.PostAction && !controller.IsPresentationBusy,
            "All four rewards must return control to the hero after the attack");
        controller.EndTurn();
        yield return WaitForCombat();
        Require(controller.CanChoosePrimaryAction, "Next hero must be able to act");
        Debug.Log($"[PerformanceProbe] Round 4, boss transformation, {spawned} new slots, four reward UI choices at 80/60/40/20 and next turn PASS");
    }

    private IEnumerator ValidateGlassCannon()
    {
        CombatSession session = controller.Session;
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var inventory = (CombatInventory)typeof(CombatSession).GetField("_inventory", fields).GetValue(session);
        foreach (CombatItemKind kind in new[] { CombatItemKind.GlassCannon, CombatItemKind.DarkSeal })
            if (session.GetItemUses(kind) == 0)
                inventory.Add(kind, 1);
        int sealUses = session.GetItemUses(CombatItemKind.DarkSeal);
        controller.UseItem(CombatItemKind.GlassCannon);
        Require(session.PendingItemConfirmation == CombatItemKind.GlassCannon, "Cannon confirmation missing");
        Capture("cannon-item");
        controller.ConfirmItemUse();
        PendingRoll pending = session.PendingRoll;
        Require(pending != null && pending.Roll.Spec.Count == 10, "Cannon must open its own pending roll");
        var rollUI = Object.FindAnyObjectByType<CombatRollUI>();
        var view = (CombatDiceView)typeof(CombatRollUI).GetField("_diceView", fields).GetValue(rollUI);
        FieldInfo arenaField = typeof(CombatDiceView).GetField("_arena", fields);
        float deadline = Time.realtimeSinceStartup + 12f;
        while (arenaField.GetValue(view) == null)
        {
            Require(Time.realtimeSinceStartup < deadline, "Cannon dice did not start");
            yield return null;
        }
        var arena = (PhysicalDiceArena)arenaField.GetValue(view);
        int[] faces = { 10, 10, 10, 10, 8, 1, 1, 1, 1, 1 }; // Reported case: 53 -> 106, still 15 damage.
        for (int i = 0; i < faces.Length; i++)
        {
            Rigidbody body = arena.Bodies[i];
            DiceGeometry.Face face = arena.Geometry.Faces.First(f => f.Value == faces[i]);
            body.rotation = Quaternion.FromToRotation(face.Normal, Vector3.up);
            body.position = PhysicalDiceArena.Origin + new Vector3((i % 5 - 2) * 1.75f,
                -arena.Geometry.LowestPoint(Vector3.zero, body.rotation), (i / 5 - 0.5f) * 1.65f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }
        for (int step = 0; step < 36; step++) arena.Step();
        while (!pending.Roll.IsResolved || controller.IsPresentationBusy)
        {
            Require(Time.realtimeSinceStartup < deadline, "Cannon result presentation timed out");
            yield return null;
        }
        Require(pending.Roll.Total == 53 && !rollUI.IsPresentingDice, "Cannon did not show its result gate");
        var cards = (List<CombatItemCardUI>)typeof(CombatRollUI).GetField("_itemCards", fields).GetValue(rollUI);
        CombatItemCardUI seal = cards.First(c => c.gameObject.activeInHierarchy && c.Kind == CombatItemKind.DarkSeal);
        seal.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left });
        Require(session.PendingItemConfirmation == CombatItemKind.DarkSeal, "The seal card is still disabled on cannon rolls");
        var confirmation = Object.FindAnyObjectByType<CombatItemConfirmationUI>();
        var impact = (Text)typeof(CombatItemConfirmationUI).GetField("impactText", fields).GetValue(confirmation);
        Require(impact.gameObject.activeInHierarchy && impact.text.Contains("53 a 106") && impact.text.Contains("15 de daño"),
            "Item confirmation must distinguish projected result from damage");
        Capture("cannon-seal-confirmation");
        int revision = pending.Roll.Revision;
        var useButton = (Button)typeof(CombatItemConfirmationUI).GetField("confirmButton", fields).GetValue(confirmation);
        Require(useButton.interactable, "Seal confirmation button is disabled");
        useButton.onClick.Invoke();
        yield return null;
        Require(pending.Roll.Total == 106 && pending.Roll.BaseTotal == 53 && pending.Roll.Revision == revision,
            "The seal must modify only the result, without repeating the physical throw");
        Require(session.GetItemUses(CombatItemKind.DarkSeal) == sealUses - 1, "Seal inventory consumption");
        var effect = (Text)typeof(CombatRollUI).GetField("effectText", fields).GetValue(rollUI);
        Require(effect.text.Contains("15 de daño"), "Result gate must show 15 damage after doubling");
        Capture("cannon-doubled-result");
        deadline = Time.realtimeSinceStartup + 12f;
        while (controller.IsPresentationBusy)
        {
            Require(Time.realtimeSinceStartup < deadline, "Seal feedback did not release the result gate");
            yield return null;
        }
        yield return null;
        var acceptButton = (Button)typeof(CombatRollUI).GetField("confirmButton", fields).GetValue(rollUI);
        Require(acceptButton.interactable, "Cannon result acceptance is still disabled");
        int bossHealth = session.Boss.Health;
        acceptButton.onClick.Invoke();
        yield return WaitForCombat();
        Require(session.Boss.Health == bossHealth - 15, "Cannon must deal exactly 15 damage for the doubled 53");
        Debug.Log("[PerformanceProbe] Cannon item card, physical 53, seal confirmation 106, preview and actual 15 damage PASS");
    }

    private IEnumerator ValidateTenDice()
    {
        var go = new GameObject("TenDiceProbe", typeof(RectTransform), typeof(RawImage), typeof(CombatDiceView));
        var view = go.GetComponent<CombatDiceView>();
        bool settled = false;
        // Fair dice, as the game throws by default (DAI-39): the scout simulation runs inside this probe too.
        var spec = new DiceSpec(10, 10);
        var fairDice = new FairDiceSettings();
        var deck = new FairDiceDeck(new SystemRandomSource(0), fairDice.copiesPerFace, fairDice.repeatWeight);
        view.Begin(spec, Color.yellow, new DiceThrowPlan(CombatRandomSeed.FromSystemEntropy(), deck.Draw(spec)),
            values => settled = values.Count == 10);
        float deadline = Time.realtimeSinceStartup + 40f;
        while (view.IsBusy)
        {
            Require(Time.realtimeSinceStartup < deadline && !view.HasFailed, "10d10 timed out");
            yield return null;
        }
        Require(settled, "10d10 result missing");
        yield return Delay(1f);
        Require(!(bool)typeof(CombatDiceView).GetField("_renderDirty", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view), "Settled dice must stop rendering");
        view.Clear();
        Require(go.GetComponent<RawImage>().texture == null, "Dice texture must release");
        Object.Destroy(go);
        Debug.Log("[PerformanceProbe] 10d10, stopped preview rendering and texture cleanup PASS");
    }
    private IEnumerator ValidateDiceRetry()
    {
        var roll = new DiceRoll(new DiceSpec(2, 6));
        roll.AddModifier("Prueba", 4);
        roll.Multiply(2);
        int callbacks = 0, retries = 0;
        CombatDiceStageUI stage = null;
        Action begin = () => stage.Begin("Prueba", "REINTENTO MANUAL", roll, Color.yellow, faces =>
        {
            callbacks++;
            Require(roll.TrySetPhysicalFaces(roll.Revision, faces), "Retry result must resolve the same roll");
        });
        stage = CombatDiceStageUI.Create(CombatUIFactory.FindOrCreateCanvas(), () => { retries++; begin(); });
        FieldInfo arenaField = typeof(CombatDiceView).GetField("_arena", BindingFlags.Instance | BindingFlags.NonPublic);
        begin();
        float deadline = Time.realtimeSinceStartup + 8f;
        while (arenaField.GetValue(stage.DiceView) == null)
        {
            Require(Time.realtimeSinceStartup < deadline, "Retry stage did not open");
            yield return null;
        }
        var failedArena = (PhysicalDiceArena)arenaField.GetValue(stage.DiceView);
        foreach (Rigidbody body in failedArena.Bodies)
        {
            body.position = PhysicalDiceArena.Origin + Vector3.up * 2f;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.Sleep();
        }
        for (int step = 0; step < 1201; step++) failedArena.Step();
        yield return Delay(0.3f);
        Require(stage.HasFailed && !stage.IsBusy && !roll.IsResolved && callbacks == 0 && retries == 0,
            "A failed roll must wait for the user without delivering a result");
        Require(ReferenceEquals(arenaField.GetValue(stage.DiceView), failedArena), "Failed dice must not restart themselves");
        var retry = (Button)typeof(CombatDiceStageUI).GetField("_retry", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
        Require(retry.gameObject.activeInHierarchy, "Failed roll must show its retry button");
        retry.onClick.Invoke();
        Require(retries == 1, "Retry click was not delivered");
        deadline = Time.realtimeSinceStartup + 8f;
        while (arenaField.GetValue(stage.DiceView) == null)
        {
            Require(Time.realtimeSinceStartup < deadline, "Retry did not start a new physical tray");
            yield return null;
        }
        var retryArena = (PhysicalDiceArena)arenaField.GetValue(stage.DiceView);
        Require(!ReferenceEquals(retryArena, failedArena), "Explicit retry must create a fresh tray");
        for (int i = 0; i < retryArena.Bodies.Count; i++)
        {
            Rigidbody body = retryArena.Bodies[i];
            body.rotation = Quaternion.identity;
            body.position = PhysicalDiceArena.Origin + new Vector3(i * 2f - 1f,
                -retryArena.Geometry.LowestPoint(Vector3.zero, body.rotation), 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }
        for (int step = 0; step < 36; step++) retryArena.Step();
        while (!stage.IsComplete)
        {
            Require(Time.realtimeSinceStartup < deadline, "Retried dice did not finish their presentation");
            yield return null;
        }
        Require(callbacks == 1 && roll.IsResolved && roll.Total == (roll.FaceTotal + 4) * 2,
            "Explicit retry must resolve once and preserve modifiers");
        stage.Clear();
        Object.Destroy(stage.gameObject);
        Debug.Log("[PerformanceProbe] Failed dice wait for explicit retry; button, result callback and modifiers PASS");
    }
    private static MethodInfo Method(string name) => typeof(CombatFeedbackVfx).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
    private void Capture(string name)
    {
        Camera camera = Camera.main;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var oldCameras = canvases.Select(c => c.worldCamera).ToArray();
        var oldDistances = canvases.Select(c => c.planeDistance).ToArray();
        const int width = 1920, height = 1080;
        var rt = new RenderTexture(width, height, 24);
        var oldTarget = camera.targetTexture;
        var previous = RenderTexture.active;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            foreach (Canvas canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
            }
            Canvas.ForceUpdateCanvases();
            feedback.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            System.IO.Directory.CreateDirectory("Logs/PerformanceCaptures");
            System.IO.File.WriteAllBytes("Logs/PerformanceCaptures/" + name + ".png", texture.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = RenderMode.ScreenSpaceOverlay;
                canvases[i].worldCamera = oldCameras[i];
                canvases[i].planeDistance = oldDistances[i];
            }
            camera.targetTexture = oldTarget;
            RenderTexture.active = previous;
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(texture);
        }
    }
    private static IEnumerator Delay(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
