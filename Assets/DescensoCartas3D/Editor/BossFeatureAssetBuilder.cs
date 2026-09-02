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
            GameObject cubePrefab = CreateDiePrefab(CubePrefabPath, PrimitiveType.Cube, material);
            GameObject spherePrefab = CreateDiePrefab(SpherePrefabPath, PrimitiveType.Sphere, material);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            PatchScenes(cubePrefab, spherePrefab);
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

        private static GameObject CreateDiePrefab(string path, PrimitiveType primitive, Material material)
        {
            GameObject temporary = GameObject.CreatePrimitive(primitive);
            temporary.name = Path.GetFileNameWithoutExtension(path);
            temporary.transform.localScale = Vector3.one * 0.35f;
            Collider collider = temporary.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            MeshRenderer renderer = temporary.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temporary, path);
            Object.DestroyImmediate(temporary);
            return prefab;
        }

        private static void PatchScenes(GameObject cubePrefab, GameObject spherePrefab)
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
                    GameObject boss = FindSceneGameObject(scene, "Jefe");
                    GameObject diceSpawn = FindSceneGameObject(scene, "DiceVfxSpawn");
                    if (diceSpawn == null) diceSpawn = new GameObject("DiceVfxSpawn");
                    diceSpawn.transform.SetPositionAndRotation(
                        boss != null ? boss.transform.position + Vector3.up * 0.8f : Vector3.up * 0.8f,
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
