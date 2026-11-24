using System.IO;
using System.Linq;
using DescensoCartas3D.Combat;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DescensoCartas3D.EditorTools
{
    /// <summary>
    /// Brings the character selection (Flujo de Pantallas) in line with the combat catalog. Each role of the selection
    /// shows the art of the hero that plays it (El Mago attacks, El Golem is the tank, El Ahorcado the healer), and its
    /// cards read health, dice and ability from the catalog through <see cref="HeroCardData"/>, so the selection and the
    /// combat never disagree. Runs <see cref="UIReadabilityInstaller"/> first. Idempotent: what is right is left alone.
    /// </summary>
    public static class HeroSelectionInstaller
    {
        private const string FlowScenePath = "Assets/DescensoCartas3D/Scenes/Flujo de Pantallas.unity";
        private const string CatalogPath = "Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset";
        private const string Images = "Assets/UI/Images/";

        /// <summary>Each role of the selection (the cardClass of its UICards and its zoom), its hero and the art it shows.</summary>
        private static readonly (int cardClass, string zoom, string cardKey, string cardArt, string zoomArt)[] Roles =
        {
            (0, "DPSZoom", "Carta_1", "DpsPlaceholder 1.png", "DpsZoomPlaceholder 1.png"), // El Mago: ataque
            (1, "TNKZoom", "Carta_3", "HlrPlaceholder 1.png", "HlrZoomPlaceholder 1.png"), // El Golem: escudo
            (2, "HLRZoom", "Carta_2", "TnkPlaceholder 2.png", "TnkZoomPlaceholder 1.png"), // El Ahorcado: cura
        };

        [MenuItem("Tools/Descenso al Infierno/Héroes/Actualizar la selección de personajes")]
        public static void ApplyFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string active = SceneManager.GetActiveScene().path;
            Apply();
            if (!string.IsNullOrEmpty(active) && File.Exists(active)) EditorSceneManager.OpenScene(active, OpenSceneMode.Single);
        }

        /// <summary>Batch entry point (-executeMethod): the readability pass, then the hero cards.</summary>
        public static void ApplyBatch()
        {
            UIReadabilityInstaller.ApplyBatch();
            Apply();
        }

        private static void Apply()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError("[Héroes] No se encontró el catálogo de combate en " + CatalogPath + ".");
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(FlowScenePath, OpenSceneMode.Single);
            int changes = 0;

            foreach (UICards card in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UICards>(true)))
            {
                var role = Roles.FirstOrDefault(r => r.cardClass == card.cardClass);
                if (role.cardKey == null) continue;
                changes += SetSprite(card.transform.Find("Visual")?.GetComponent<Image>(), Images + role.cardArt);
                changes += Bind(card.gameObject, role.cardKey, Label(card.transform, "HP_Txt"), Label(card.transform, "Dice_Txt"),
                    Label(card.transform, "AbilityDice_Txt"), null, catalog);
                // Plain words: the attacker's tag said "Boost".
                TMP_Text tag = Label(card.transform, "Ability_Txt");
                if (tag != null && tag.text == "Boost")
                {
                    tag.text = "Ataque";
                    Touch(tag);
                    changes++;
                }
            }

            foreach (var role in Roles)
            {
                Transform zoom = Find(scene, role.zoom);
                if (zoom == null)
                {
                    Debug.LogWarning($"[Héroes] Flujo de Pantallas no tiene {role.zoom}.");
                    continue;
                }
                changes += SetSprite(zoom.GetComponent<Image>(), Images + role.zoomArt);
                // The zoom's numbers are placed like the card's: health top left, attack die top right, ability die below.
                TMP_Text health = null, attack = null, ability = null, abilityName = null;
                foreach (TMP_Text text in zoom.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.transform.parent != zoom) continue;
                    if (text.name.StartsWith("Ability_Name_Txt")) abilityName = text;
                    if (!int.TryParse((text.text ?? string.Empty).Trim(), out _)) continue;
                    Vector2 position = text.rectTransform.anchoredPosition;
                    if (position.y > 150f && position.x < 0f) health = text;
                    else if (position.y > 150f) attack = text;
                    else ability = text;
                }
                changes += Bind(zoom.gameObject, role.cardKey, health, attack, ability, abilityName, catalog);
            }

            if (changes > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[Héroes] Selección de personajes actualizada: {changes} cambios.");
        }

        /// <summary>A <see cref="HeroCardData"/> on <paramref name="owner"/> for <paramref name="cardKey"/>, its labels wired and filled.</summary>
        private static int Bind(GameObject owner, string cardKey, TMP_Text health, TMP_Text attack, TMP_Text ability, TMP_Text abilityName,
            CombatCatalog catalog)
        {
            int changes = 0;
            HeroCardData data = owner.GetComponent<HeroCardData>();
            if (data == null)
            {
                data = owner.AddComponent<HeroCardData>();
                changes++;
            }
            var serialized = new SerializedObject(data);
            changes += SetString(serialized.FindProperty("cardKey"), cardKey);
            changes += SetReference(serialized.FindProperty("health"), health);
            changes += SetReference(serialized.FindProperty("attackDie"), attack);
            changes += SetReference(serialized.FindProperty("abilityDie"), ability);
            changes += SetReference(serialized.FindProperty("abilityName"), abilityName);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // A long ability name ("Muralla de Piedra") shrinks to one line instead of climbing over the art.
            if (abilityName != null && !abilityName.enableAutoSizing)
            {
                abilityName.fontSizeMax = abilityName.fontSize;
                abilityName.fontSizeMin = Mathf.Min(abilityName.fontSize, 16f);
                abilityName.enableAutoSizing = true;
                Touch(abilityName);
                changes++;
            }

            // Show the catalog's values in the scene too, so the layout is judged on the real numbers.
            string[] before = { health?.text, attack?.text, ability?.text, abilityName?.text };
            data.Apply(catalog);
            TMP_Text[] labels = { health, attack, ability, abilityName };
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i] == null || labels[i].text == before[i]) continue;
                Touch(labels[i]);
                changes++;
            }
            return changes;
        }

        private static int SetString(SerializedProperty property, string value)
        {
            if (property.stringValue == value) return 0;
            property.stringValue = value;
            return 1;
        }

        private static int SetReference(SerializedProperty property, Object value)
        {
            if (value == null || property.objectReferenceValue == value) return 0;
            property.objectReferenceValue = value;
            return 1;
        }

        private static int SetSprite(Image image, string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (image == null || sprite == null)
            {
                if (sprite == null) Debug.LogWarning("[Héroes] No existe el sprite " + path + ".");
                return 0;
            }
            if (image.sprite == sprite) return 0;
            image.sprite = sprite;
            Touch(image);
            return 1;
        }

        private static TMP_Text Label(Transform root, string name)
            => root.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(text => text.name.Trim() == name);

        private static Transform Find(Scene scene, string name)
            => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);

        private static void Touch(Component component)
        {
            EditorUtility.SetDirty(component);
            if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }
    }
}
