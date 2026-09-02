using System.IO;
using DescensoCartas3D.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DescensoCartas3D.EditorTools
{
    public static class BossFeatureAssetBuilder
    {
        private const string CatalogPath = "Assets/DescensoCartas3D/Resources/CombatData/DefaultCombatCatalog.asset";
        private const string MaterialFolder = "Assets/DescensoCartas3D/Materials/VFX";
        private const string PrefabFolder = "Assets/DescensoCartas3D/Prefabs/VFX";
        private const string DieMaterialPath = MaterialFolder + "/M_DiceVfx.mat";
        private const string PipMaterialPath = MaterialFolder + "/M_DicePips.mat";
        private const string PhysicsMaterialPath = MaterialFolder + "/PM_DiceBounce.asset";
        private const string CubePrefabPath = PrefabFolder + "/DiceCubeVfx.prefab";
        private const string SpherePrefabPath = PrefabFolder + "/DiceSphereVfx.prefab";

        private static readonly string[] ScenePaths =
        {
            "Assets/DescensoCartas3D/Scenes/MesaAuto.unity",
            "Assets/DescensoCartas3D/Scenes/MesaCartas3D.unity"
        };

        [MenuItem("Tools/Descenso al Infierno/Construir integración visual del jefe")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAssets();
            Debug.Log("[Descenso] Integración visual del jefe actualizada.");
        }

        public static void BuildAndValidateBatch()
        {
            BuildAssets();
            BossFeatureValidation.Run();
            Debug.Log("[Descenso] Integración y validación del jefe completadas.");
        }

        public static void BuildAssets()
        {
            ConfigureCatalog();
            EnsureFolders();
            Material material = CreateMaterial();
            Material pipMaterial = CreatePipMaterial();
            PhysicsMaterial physicsMaterial = CreatePhysicsMaterial();
            GameObject cubePrefab = CreateDiePrefab(CubePrefabPath, PrimitiveType.Cube, material, pipMaterial, physicsMaterial);
            GameObject spherePrefab = CreateDiePrefab(SpherePrefabPath, PrimitiveType.Sphere, material, null, physicsMaterial);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            PatchScenes(cubePrefab, spherePrefab, physicsMaterial);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ConfigureCatalog()
        {
            CombatCatalog catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CatalogPath);
            if (catalog == null) throw new FileNotFoundException("No se encontró el catálogo de combate.", CatalogPath);

            var serialized = new SerializedObject(catalog);
            SerializedProperty boss = serialized.FindProperty("boss");
            SetString(boss, "id", "el_juez");
            SetString(boss, "displayName", "El Juez");
            SetInt(boss, "maxHealth", 50);
            SetDice(boss.FindPropertyRelative("basicAttackDice"), 1, 8, 0);
            SetDice(boss.FindPropertyRelative("chargedAttackDice"), 2, 8, 0);
            SetString(boss, "timedAbilityName", "Condena encadenada");
            boss.FindPropertyRelative("timedAbilityKind").enumValueIndex = (int)BossAbilityKind.ChainTargets;
            SetInt(boss, "abilityInterval", 2);

            SerializedProperty phases = boss.FindPropertyRelative("phases");
            phases.arraySize = 1;
            SerializedProperty phase = phases.GetArrayElementAtIndex(0);
            SetString(phase, "displayName", "Cadenas gemelas");
            phase.FindPropertyRelative("healthThreshold").floatValue = 0.5f;
            SetInt(phase, "attackBonus", 0);
            SetInt(phase, "abilityInterval", 2);
            SetInt(phase, "chainedTargetCount", 2);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        private static void EnsureFolders()
        {
            Directory.CreateDirectory(MaterialFolder);
            Directory.CreateDirectory(PrefabFolder);
            AssetDatabase.Refresh();
        }

        private static Material CreateMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(DieMaterialPath);
            Shader shader = GraphicsSettings.defaultRenderPipeline != null
                ? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Standard");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, DieMaterialPath);
            }

            material.shader = shader;
            material.enableInstancing = true;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.2f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreatePipMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(PipMaterialPath);
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Standard");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, PipMaterialPath);
            }

            material.shader = shader;
            material.enableInstancing = true;
            Color color = new Color(0.025f, 0.018f, 0.02f, 1f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static PhysicsMaterial CreatePhysicsMaterial()
        {
            PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicsMaterialPath);
            if (material == null)
            {
                material = new PhysicsMaterial("PM_DiceBounce");
                AssetDatabase.CreateAsset(material, PhysicsMaterialPath);
            }

            material.bounciness = 0.34f;
            material.dynamicFriction = 0.54f;
            material.staticFriction = 0.62f;
            material.bounceCombine = PhysicsMaterialCombine.Maximum;
            material.frictionCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject CreateDiePrefab(
            string path,
            PrimitiveType primitive,
            Material material,
            Material pipMaterial,
            PhysicsMaterial physicsMaterial)
        {
            GameObject temporary = GameObject.CreatePrimitive(primitive);
            try
            {
                temporary.name = Path.GetFileNameWithoutExtension(path);
                temporary.transform.localScale = Vector3.one * 1.2f;
                Collider collider = temporary.GetComponent<Collider>();
                if (collider != null)
                {
                    collider.sharedMaterial = physicsMaterial;
                    collider.isTrigger = false;
                }
                Rigidbody body = temporary.AddComponent<Rigidbody>();
                body.mass = 1f;
                body.useGravity = false;
                body.isKinematic = true;
                body.detectCollisions = false;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.maxAngularVelocity = 35f;
                body.solverIterations = 8;
                body.solverVelocityIterations = 4;
                MeshRenderer renderer = temporary.GetComponent<MeshRenderer>();
                ConfigureRenderer(renderer, material);
                if (primitive == PrimitiveType.Cube && pipMaterial != null) AddCubePips(temporary.transform, pipMaterial);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temporary, path);
                if (prefab == null) throw new IOException($"No se pudo guardar el prefab de dado en {path}.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(temporary);
            }
        }

        private static void AddCubePips(Transform parent, Material material)
        {
            CreatePip("Pip_Front", parent, new Vector3(0f, 0f, 0.515f), new Vector3(0.12f, 0.12f, 0.035f), material);
            CreatePip("Pip_Back", parent, new Vector3(0f, 0f, -0.515f), new Vector3(0.12f, 0.12f, 0.035f), material);
            CreatePip("Pip_Right", parent, new Vector3(0.515f, 0f, 0f), new Vector3(0.035f, 0.12f, 0.12f), material);
            CreatePip("Pip_Left", parent, new Vector3(-0.515f, 0f, 0f), new Vector3(0.035f, 0.12f, 0.12f), material);
            CreatePip("Pip_Top", parent, new Vector3(0f, 0.515f, 0f), new Vector3(0.12f, 0.035f, 0.12f), material);
            CreatePip("Pip_Bottom", parent, new Vector3(0f, -0.515f, 0f), new Vector3(0.12f, 0.035f, 0.12f), material);
        }

        private static void CreatePip(
            string name,
            Transform parent,
            Vector3 position,
            Vector3 scale,
            Material material)
        {
            GameObject pip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pip.name = name;
            pip.transform.SetParent(parent, false);
            pip.transform.localPosition = position;
            pip.transform.localScale = scale;
            Collider collider = pip.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            ConfigureRenderer(pip.GetComponent<MeshRenderer>(), material);
        }

        private static void ConfigureRenderer(MeshRenderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = false;
        }

        private static void PatchScenes(
            GameObject cubePrefab,
            GameObject spherePrefab,
            PhysicsMaterial physicsMaterial)
        {
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for (int i = 0; i < ScenePaths.Length; i++)
                {
                    string path = ScenePaths[i];
                    if (!File.Exists(path)) continue;
                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    CombatController controller = FindSceneComponent<CombatController>(scene);
                    if (controller == null) continue;
                    var controllerSerialized = new SerializedObject(controller);
                    SetFloat(controllerSerialized, "bossActionDelay", 0.25f);
                    controllerSerialized.ApplyModifiedPropertiesWithoutUndo();
                    GameObject boss = FindSceneGameObject(scene, "Jefe");
                    GameObject diceSpawn = FindSceneGameObject(scene, "DiceVfxSpawn");
                    if (diceSpawn == null) diceSpawn = new GameObject("DiceVfxSpawn");
                    diceSpawn.transform.SetPositionAndRotation(
                        boss != null ? boss.transform.position + Vector3.up * 0.12f : Vector3.up * 0.18f,
                        Quaternion.identity);

                    BossIntentPresentationUI intent = controller.GetComponent<BossIntentPresentationUI>();
                    if (intent == null) intent = controller.gameObject.AddComponent<BossIntentPresentationUI>();
                    intent.Configure(controller, boss != null ? boss.transform : null);
                    var intentSerialized = new SerializedObject(intent);
                    SetReference(intentSerialized, "controller", controller);
                    SetReference(intentSerialized, "bossTarget", boss != null ? boss.transform : null);
                    intentSerialized.ApplyModifiedPropertiesWithoutUndo();
                    Canvas combatCanvas = FindSceneGameObject(scene, "CombatUI")?.GetComponent<Canvas>();
                    Transform intentIcon = combatCanvas != null
                        ? combatCanvas.transform.Find("BossIntentPresentation/IntentIcon")
                        : null;
                    EventTrigger intentTrigger = intentIcon != null ? intentIcon.GetComponent<EventTrigger>() : null;
                    if (intentTrigger != null) intentTrigger.triggers.Clear();
                    EditorUtility.SetDirty(intent);

                    CombatDiceVfx diceVfx = controller.GetComponent<CombatDiceVfx>();
                    if (diceVfx == null) diceVfx = controller.gameObject.AddComponent<CombatDiceVfx>();
                    var diceSerialized = new SerializedObject(diceVfx);
                    SetReference(diceSerialized, "controller", controller);
                    SetReference(diceSerialized, "spawnPoint", diceSpawn.transform);
                    SetReference(diceSerialized, "cubePrefab", cubePrefab);
                    SetReference(diceSerialized, "spherePrefab", spherePrefab);
                    SetReference(diceSerialized, "physicsMaterial", physicsMaterial);
                    SetInt(diceSerialized, "initialPoolSize", 3);
                    SetInt(diceSerialized, "maxVisibleDice", 12);
                    SetFloat(diceSerialized, "minimumRollDuration", 1.25f);
                    SetFloat(diceSerialized, "maximumRollDuration", 3.6f);
                    SetFloat(diceSerialized, "settledHoldDuration", 0.32f);
                    SetFloat(diceSerialized, "physicsStep", 0.011111f);
                    SetInt(diceSerialized, "maxSimulationStepsPerFrame", 8);
                    SetFloat(diceSerialized, "diceSpacing", 1.45f);
                    SetVector2(diceSerialized, "arenaSize", new Vector2(6.2f, 4.6f));
                    SetFloat(diceSerialized, "arenaWallHeight", 2.8f);
                    SetFloat(diceSerialized, "launchHeight", 1.1f);
                    SetFloat(diceSerialized, "launchForwardSpeed", 5.6f);
                    SetFloat(diceSerialized, "launchSideSpeed", 3.2f);
                    SetFloat(diceSerialized, "launchLift", 2.7f);
                    SetFloat(diceSerialized, "brakingStart", 1.15f);
                    SetFloat(diceSerialized, "initialLinearDamping", 0.12f);
                    SetFloat(diceSerialized, "brakingLinearDamping", 3.8f);
                    SetFloat(diceSerialized, "initialAngularDamping", 0.16f);
                    SetFloat(diceSerialized, "brakingAngularDamping", 4.8f);
                    SetFloat(diceSerialized, "settledLinearSpeed", 0.16f);
                    SetFloat(diceSerialized, "settledAngularSpeed", 0.45f);
                    SetVector3(diceSerialized, "spawnOffset", Vector3.zero);
                    SetFloat(diceSerialized, "playerPresentationHeight", 0.18f);
                    SetColor(diceSerialized, "bossRollColor", new Color(0.96f, 0.035f, 0.02f, 1f));
                    diceSerialized.ApplyModifiedPropertiesWithoutUndo();

                    EditorUtility.SetDirty(controller.gameObject);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        private static void SetDice(SerializedProperty dice, int count, int sides, int bonus)
        {
            SetInt(dice, "count", count);
            SetInt(dice, "sides", sides);
            SetInt(dice, "bonus", bonus);
        }

        private static void SetString(SerializedProperty parent, string name, string value)
        {
            parent.FindPropertyRelative(name).stringValue = value;
        }

        private static void SetInt(SerializedProperty parent, string name, int value)
        {
            parent.FindPropertyRelative(name).intValue = value;
        }

        private static void SetInt(SerializedObject serialized, string name, int value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.intValue = value;
        }

        private static void SetFloat(SerializedObject serialized, string name, float value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.floatValue = value;
        }

        private static void SetVector2(SerializedObject serialized, string name, Vector2 value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.vector2Value = value;
        }

        private static void SetVector3(SerializedObject serialized, string name, Vector3 value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.vector3Value = value;
        }

        private static void SetColor(SerializedObject serialized, string name, Color value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.colorValue = value;
        }

        private static void SetReference(SerializedObject serialized, string name, Object value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.objectReferenceValue = value;
        }

        private static T FindSceneComponent<T>(Scene scene) where T : Component
        {
            T[] components = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < components.Length; i++)
                if (components[i].gameObject.scene == scene) return components[i];
            return null;
        }

        private static GameObject FindSceneGameObject(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                    if (transforms[j].name == name) return transforms[j].gameObject;
            }
            return null;
        }
    }
}
