using System.IO;
using System.Linq;
using Travee.Activity;
using Travee.TicTacToe.World;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Travee.TicTacToe.VR.Editor
{
    /// <summary>
    /// Meniul „TRAVEE > Creează scena VR (Quest)”: face scena jocului pentru casca, pornind de la scena 3D de
    /// desktop (peisajul, tabla, personajul si interfata, asa cum le-ai aranjat), si adauga ce cere platforma:
    /// - camera Meta (OVRCameraRig) cu mainile urmarite, in locul camerei de desktop;
    /// - obiectul SessionContainer, cu controllerele pentru clinica si pentru acasa;
    /// - panourile de final ale exercitiului, luate din exemplul pachetului TRAVEE („Example Game”).
    /// Daca scena VR exista deja, doar completeaza ce lipseste: ce ai schimbat de mana in ea ramane.
    /// </summary>
    static class VRSceneSetup
    {
        const string DesktopScenePath = "Assets/Scenes/XSi0_3D.unity";
        public const string ScenePath = "Assets/Scenes/Tic Tac Toe.unity";

        const string CameraRigPrefab = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";
        const string HandPrefab = "Packages/com.meta.xr.sdk.core/Prefabs/OVRHandPrefab.prefab";

        const string TraveePackage = "com.travee.activity";
        const string ExampleSampleName = "Example Game";
        const string PanelsName = "FinishExercisePanelsContainer";

        [MenuItem("TRAVEE/Creează scena VR (Quest)", priority = 20)]
        static void CreateVRScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        /// <summary>Pentru linia de comanda: -executeMethod Travee.TicTacToe.VR.Editor.VRSceneSetup.BatchCreate</summary>
        public static void BatchCreate() => Build();

        static void Build()
        {
            bool exists = File.Exists(ScenePath);
            if (!exists)
            {
                if (!File.Exists(DesktopScenePath))
                {
                    Debug.LogError($"[TRAVEE] Lipsește scena 3D ({DesktopScenePath}). Rulează întâi TRAVEE → Creează scena X și 0 (3D).");
                    return;
                }
                AssetDatabase.CopyAsset(DesktopScenePath, ScenePath);
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var bootstrap = Object.FindAnyObjectByType<TicTacToeBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError("[TRAVEE] Scena nu are obiectul jocului (TicTacToeBootstrap).");
                return;
            }
            var so = new SerializedObject(bootstrap);
            so.FindProperty("vrMode").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            RemoveDesktopCamera();
            var rig = EnsureCameraRig();
            EnsureHand(rig, "LeftHandAnchor", 0);
            EnsureHand(rig, "RightHandAnchor", 1);
            EnsureHandTouch();
            MakeInterfaceWorldPanel();
            var panels = EnsureFinishPanels(scene);
            RemoveExtraEventSystems(panels);
            EnsureSessionContainer(panels);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            RemoveImportedSampleIfUnused();

            // Scena VR e prima in build (cu ea porneste aplicatia pe casca); celelalte raman in lista, dar nu
            // intra in .apk.
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath)
                .Select(s => new EditorBuildSettingsScene(s.path, false)).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log($"[TRAVEE] Scena VR a fost {(exists ? "actualizată" : "creată")}: {ScenePath}.");
        }

        /// <summary>Camera de desktop (cea cu DesktopHeadLook) nu mai trebuie: capul pacientului e camera Meta.</summary>
        static void RemoveDesktopCamera()
        {
            foreach (var look in Object.FindObjectsByType<DesktopHeadLook>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(look.gameObject);
        }

        static OVRCameraRig EnsureCameraRig()
        {
            var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
            if (rig != null)
            {
                if (rig.GetComponent<EditorHeadHeight>() == null) rig.gameObject.AddComponent<EditorHeadHeight>();
                rig.transform.SetPositionAndRotation(new Vector3(0f, Room3D.EyeHeight, 0f), Quaternion.identity);
                return rig;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigPrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "OVRCameraRig";
            // Rig-ul = ochii pacientului asezat, cu fata spre tabla (inainte, pe Z): recentrarea TRAVEE
            // (PatientRecenterSystem) aduce ochii pacientului exact in pozitia rig-ului din scena.
            go.transform.SetPositionAndRotation(new Vector3(0f, Room3D.EyeHeight, 0f), Quaternion.identity);
            rig = go.GetComponent<OVRCameraRig>();

            var manager = go.GetComponent<OVRManager>();
            if (manager != null)
            {
                var mso = new SerializedObject(manager);
                var origin = mso.FindProperty("_trackingOriginType");
                if (origin != null) origin.enumValueIndex = (int)OVRManager.TrackingOrigin.FloorLevel;
                mso.ApplyModifiedPropertiesWithoutUndo();
            }
            go.AddComponent<EditorHeadHeight>();
            return rig;
        }

        /// <summary>Mana urmarita de casca (model + schelet), sub ancora ei din OVRCameraRig. 0 = stanga, 1 = dreapta.</summary>
        static void EnsureHand(OVRCameraRig rig, string anchorName, int side)
        {
            var anchor = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == anchorName);
            if (anchor == null || anchor.GetComponentInChildren<OVRHand>(true) != null) return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandPrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
            go.name = side == 0 ? "ManaStanga" : "ManaDreapta";

            SetInt(go.GetComponent<OVRHand>(), "HandType", side);
            SetInt(go.GetComponent<OVRSkeleton>(), "_skeletonType", side);
            SetInt(go.GetComponent<OVRMesh>(), "_meshType", side);
        }

        /// <summary>Obiectul „AtingereMana”: alegerea casutelor cu mana (setarile sensibilitatii sunt in Inspector).</summary>
        static void EnsureHandTouch()
        {
            if (Object.FindAnyObjectByType<HandTouchInput>(FindObjectsInactive.Include) != null) return;
            new GameObject("AtingereMana").AddComponent<HandTouchInput>();
        }

        /// <summary>
        /// Interfata (Canvas-ul „Interfata” cu cele patru ecrane) trece „in lume”: in casca un Canvas „pe ecran” nu
        /// se vede. Ecranele devin panouri asezate ca pe desktop: textele jocului langa coltul de sus al tablei,
        /// rezultatul langa tabla (amandoua fara fundal), moneda pe tot campul vizual. Fara butoane si meniu: in VR
        /// jocul il conduce platforma. Se aplica de fiecare data, ca sa poti reface interfata din cod.
        /// </summary>
        static void MakeInterfaceWorldPanel()
        {
            var gameScreen = Object.FindAnyObjectByType<UI.GameScreen>(FindObjectsInactive.Include);
            var canvas = gameScreen != null ? gameScreen.GetComponentInParent<Canvas>(true) : null;
            if (canvas == null)
            {
                Debug.LogWarning("[TRAVEE] Nu găsesc interfața în scenă (Canvas-ul cu GameScreen); panourile VR nu au fost făcute.");
                return;
            }

            UI.UIFactory.MakeWorldPanel(canvas, MetersPerUnit);
            gameScreen.LayoutForPanel();
            var coin = canvas.GetComponentInChildren<UI.CoinFlipScreen>(true);
            if (coin != null)
            {
                // Aranjarea de desktop, dar fundalul patrat (nu 16:9): in casca se vede si mult in sus si in jos.
                coin.LayoutFullScreen();
                coin.UseTransparentBackground();
                UI.UIFactory.Detach((RectTransform)coin.transform, new Vector2(1920f, 1920f));
            }
            var result = canvas.GetComponentInChildren<UI.ResultScreen>(true);
            if (result != null) result.LayoutForPanel();

            if (canvas.GetComponent<VRInfoPanel>() == null) canvas.gameObject.AddComponent<VRInfoPanel>();

            // Pozitiile de pornire, ca in fereastra Scene sa vezi aproximativ cum arata (la rulare le tine
            // VRInfoPanel, dupa tabla si capul pacientului).
            var board = Object.FindAnyObjectByType<World.Board3DView>();
            if (board == null) return;
            canvas.transform.SetPositionAndRotation(board.transform.position, Quaternion.identity);
            float boardHalf = Vector3.Distance(board.TopEdgeCenter, board.transform.position) / MetersPerUnit;
            const float gap = 0.04f / MetersPerUnit;
            var g = (RectTransform)gameScreen.transform;
            g.anchoredPosition = new Vector2(boardHalf + gap + g.sizeDelta.x / 2f, boardHalf - g.sizeDelta.y / 2f);
            if (result != null)
            {
                var r = (RectTransform)result.transform;
                r.anchoredPosition = new Vector2(boardHalf + gap + r.sizeDelta.x / 2f, 0f);
            }
            if (coin != null)
            {
                coin.transform.localScale = Vector3.one * (2.6f / (1920f * MetersPerUnit));
                coin.transform.localPosition = new Vector3(0f, 0f, -0.1f / MetersPerUnit);
            }
        }

        /// <summary>O unitate a Canvas-ului in lume = 0,5 mm (textele de 50 de unitati au 2,5 cm).</summary>
        const float MetersPerUnit = 0.0005f;

        static void SetInt(Object target, string property, int value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            var p = so.FindProperty(property);
            if (p == null) return;
            if (p.propertyType == SerializedPropertyType.Enum)
            {
                // Valorile enum-urilor Meta (Hand/SkeletonType/MeshType) incep cu None = -1, deci indexul in
                // lista e valoarea + 1. Cautam dupa nume, ca sa nu depindem de ordine.
                string wanted = value == 0 ? "Left" : "Right";
                int index = System.Array.FindIndex(p.enumNames, n => n.EndsWith(wanted));
                if (index >= 0) p.enumValueIndex = index;
            }
            else p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Panourile de final (clinica / acasa) nu sunt in pachet ca prefab, ci in scena exemplului. Importam
        /// exemplul (Package Manager → Samples), copiem panourile in scena noastra si apoi stergem exemplul.
        /// </summary>
        static FinishExercisePanelsController EnsureFinishPanels(Scene target)
        {
            var existing = Object.FindAnyObjectByType<FinishExercisePanelsController>(FindObjectsInactive.Include);
            if (existing != null) return existing;

            var sample = Sample.FindByPackage(TraveePackage, null).FirstOrDefault(s => s.displayName == ExampleSampleName);
            if (string.IsNullOrEmpty(sample.displayName))
            {
                Debug.LogWarning("[TRAVEE] Nu găsesc exemplul „Example Game” al pachetului TRAVEE: panourile de final lipsesc.");
                return null;
            }
            if (!sample.isImported) sample.Import(Sample.ImportOptions.HideImportWindow | Sample.ImportOptions.OverridePreviousImports);
            AssetDatabase.Refresh();

            string importPath = ToAssetPath(sample.importPath);
            string examplePath = AssetDatabase.FindAssets("t:Scene", new[] { importPath })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            if (examplePath == null)
            {
                Debug.LogWarning("[TRAVEE] Exemplul importat nu are scenă: panourile de final lipsesc.");
                return null;
            }

            var example = EditorSceneManager.OpenScene(examplePath, OpenSceneMode.Additive);
            var source = example.GetRootGameObjects().FirstOrDefault(go => go.name == PanelsName);
            FinishExercisePanelsController result = null;
            if (source != null)
            {
                var copy = Object.Instantiate(source);
                copy.name = PanelsName;
                SceneManager.MoveGameObjectToScene(copy, target);
                result = copy.GetComponentInChildren<FinishExercisePanelsController>(true);
            }
            EditorSceneManager.CloseScene(example, true);
            if (result == null) Debug.LogWarning("[TRAVEE] Nu am găsit panourile de final în scena exemplului.");
            return result;
        }

        /// <summary>
        /// Panourile aduc propriul EventSystem (pentru razele din maini). Al jocului de desktop (mouse) nu mai
        /// trebuie: doua EventSystem-uri active in aceeasi scena se incurca.
        /// </summary>
        static void RemoveExtraEventSystems(FinishExercisePanelsController panels)
        {
            if (panels == null) return;
            foreach (var es in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!es.transform.IsChildOf(panels.transform.root)) Object.DestroyImmediate(es.gameObject);
        }

        static void EnsureSessionContainer(FinishExercisePanelsController panels)
        {
            var container = Object.FindAnyObjectByType<SessionContainer>(FindObjectsInactive.Include);
            GameObject go;
            if (container == null)
            {
                go = new GameObject("SessionContainer");
                container = go.AddComponent<SessionContainer>();
            }
            else go = container.gameObject;

            // (Nu cu „??”: pentru obiectele Unity, o componenta lipsa nu e null „adevarat”.)
            var clinical = go.GetComponent<ClinicalUseController>();
            if (clinical == null) clinical = go.AddComponent<ClinicalUseController>();
            var home = go.GetComponent<HomeUseController>();
            if (home == null) home = go.AddComponent<HomeUseController>();
            if (go.GetComponent<StandaloneTestMode>() == null) go.AddComponent<StandaloneTestMode>();

            var so = new SerializedObject(container);
            so.FindProperty("_clinicalUseController").objectReferenceValue = clinical;
            so.FindProperty("_homeUseController").objectReferenceValue = home;
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (Object manager in new Object[] { clinical, home })
            {
                var mso = new SerializedObject(manager);
                var p = mso.FindProperty("_finishExercisePanelsController");
                if (p != null && p.objectReferenceValue == null) p.objectReferenceValue = panels;
                mso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>Exemplul importat (scripturi, scena) nu mai trebuie dupa copiere, daca scena nu foloseste nimic din el.</summary>
        static void RemoveImportedSampleIfUnused()
        {
            var sample = Sample.FindByPackage(TraveePackage, null).FirstOrDefault(s => s.displayName == ExampleSampleName);
            if (string.IsNullOrEmpty(sample.displayName) || !sample.isImported) return;
            string importPath = ToAssetPath(sample.importPath);
            if (AssetDatabase.GetDependencies(ScenePath, true).Any(d => d.StartsWith(importPath)))
            {
                Debug.LogWarning($"[TRAVEE] Scena VR folosește fișiere din exemplul importat ({importPath}); îl las în proiect.");
                return;
            }
            AssetDatabase.DeleteAsset(importPath);
            // Golim si folderele parinte ramase goale (Assets/Samples/TRAVEE Activity SDK/<versiune>).
            string parent = Path.GetDirectoryName(importPath)?.Replace('\\', '/');
            while (!string.IsNullOrEmpty(parent) && parent != "Assets" && AssetDatabase.IsValidFolder(parent)
                   && AssetDatabase.FindAssets("", new[] { parent }).Length == 0)
            {
                AssetDatabase.DeleteAsset(parent);
                parent = Path.GetDirectoryName(parent)?.Replace('\\', '/');
            }
        }

        static string ToAssetPath(string fullPath)
        {
            string p = fullPath.Replace('\\', '/');
            string root = Path.GetFullPath(".").Replace('\\', '/') + "/";
            return p.StartsWith(root) ? p.Substring(root.Length) : p;
        }
    }
}
