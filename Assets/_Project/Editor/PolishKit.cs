using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Pulido visual sobre las escenas YA GUARDADAS (sin regenerarlas, para no perder los ajustes a mano). Todo es idempotente.
//  1. Nivel 1: los rótulos pintados en la pared (números 4 y 7, avisos) se rehacen con el trazo a mano del Nivel 3 (antes eran pixel-art).
//  2. Nivel 1: más objetos en el pasillo (sillas de ruedas, material médico, cajas...), pegados a las paredes y sin tapar el paso.
//  3. Niveles 1, 2 y 3: la linterna del pack se ve en la mano del jugador (FlashlightViewmodel).
public static class PolishKit
{
    const string Level1 = "Assets/_Project/Scenes/Level01_Ward.unity";
    const string Level2 = "Assets/_Project/Scenes/Level02_Service.unity";
    const string Level3 = "Assets/_Project/Scenes/Level03_ResearchWing.unity";
    const string FlashlightPrefab = "Assets/NomadicUV/Rechargeable Tactical Flashlight/Prefab/Rechargeable Tactical Flashlight.prefab";

    public static string LastReport = "";   // resumen de la última ejecución (para comprobarlo sin abrir la consola)

    static bool CanRun()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("PolishKit: detén el juego primero."); return false; }
        return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
    }

    // ---------------------------------------------------------------- 1. Rótulos a mano

    [MenuItem("Don't Look Back/Nivel 1: rótulos pintados a mano (escena guardada)")]
    static void HandPaintedSigns()
    {
        if (!CanRun()) return;
        Scene scene = EditorSceneManager.OpenScene(Level1, OpenSceneMode.Single);
        // nombre del objeto -> texto del rótulo y goteos
        var signs = new Dictionary<string, (string text, int drip)>
        {
            { "Clue_4", ("4", 2) }, { "Clue_7", ("7", 2) }, { "Clue_PRIMERO", ("PRIMERO", 1) },
            { "Clue_NO_TE_GIRES", ("NO TE GIRES", 2) }, { "Clue_SERVICIOS___SUBSUELO", ("SERVICIOS / SUBSUELO", 1) },
        };
        int done = 0;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (!signs.TryGetValue(t.name, out var s)) continue;
            Renderer r = t.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) continue;
            Texture2D tex = Level03Art.SignTexture(s.text, s.drip, "L1_");
            r.sharedMaterial.SetTexture("_BaseMap", tex);
            r.sharedMaterial.SetFloat("_Cutoff", 0.35f);
            EditorUtility.SetDirty(r.sharedMaterial);
            Vector3 sc = t.localScale;
            t.localScale = new Vector3(sc.y * tex.width / tex.height, sc.y, sc.z);   // se conserva el alto; el ancho sigue la proporción del nuevo trazo
            done++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Nivel 1: " + done + " rótulos rehechos a mano.");
    }

    // ---------------------------------------------------------------- 2. Más objetos en el pasillo

    static readonly string[] CorridorProps =
    {
        "Assets/Abandoned_Asylum/Prefabs/WheelChair.prefab",
        "Assets/Abandoned_Asylum/Prefabs/MedRack.prefab",
        "Assets/Abandoned_Asylum/Prefabs/MedRack_V2.prefab",
        "Assets/Abandoned_Asylum/Prefabs/Crutches.prefab",
        "Assets/Abandoned_Asylum/Prefabs/Box_V1.prefab",
        "Assets/Abandoned_Asylum/Prefabs/Box_V2.prefab",
        "Assets/Abandoned_Asylum/Prefabs/CaseMetallic.prefab",
        "Assets/Abandoned_Asylum/Prefabs/ChairOffice.prefab",
        "Assets/Abandoned_Asylum/Prefabs/Bench.prefab",
        "Assets/Abandoned_Asylum/Prefabs/SheetRack.prefab",
    };

    [MenuItem("Don't Look Back/Nivel 1: más objetos en el pasillo (escena guardada)")]
    static void CorridorDressing()
    {
        if (!CanRun()) return;
        Scene scene = EditorSceneManager.OpenScene(Level1, OpenSceneMode.Single);
        Physics.SyncTransforms();

        GameObject propsGo = GameObject.Find("Props");
        Transform parent = propsGo != null ? propsGo.transform : null;
        Transform old = parent != null ? parent.Find("CorridorExtra") : GameObject.Find("CorridorExtra")?.transform;
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform root = new GameObject("CorridorExtra").transform;
        if (parent != null) root.SetParent(parent, false);

        var prefabs = new List<GameObject>();
        foreach (string p in CorridorProps) { var g = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (g != null) prefabs.Add(g); }
        if (prefabs.Count == 0) { Debug.LogWarning("PolishKit: no se encontraron los prefabs de Abandoned_Asylum."); return; }

        // Puntos que hay que dejar libres: objetos interactivos, documentos y puertas
        var keepClear = new List<Vector3>();
        foreach (Interactable i in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include)) keepClear.Add(i.transform.position);

        Random.State keep = Random.state;
        Random.InitState(41);
        int placed = 0, noWall = 0, doorway = 0, tooNear = 0, tooBig = 0, blocked = 0;
        float lastX0 = -99f, lastX1 = -99f;   // separación mínima en cada pared
        for (float x = 4f; x <= 46f && placed < 18; x += 1.9f)
            for (int side = -1; side <= 1; side += 2)
            {
                if (placed >= 18) break;
                if (Random.value < 0.15f) continue;
                float lastX = side < 0 ? lastX0 : lastX1;
                if (x - lastX < 2.6f) continue;
                Vector3 origin = new Vector3(x, 1.0f, 6f);
                if (!Physics.Raycast(origin, Vector3.forward * side, out RaycastHit wall, 2.6f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(wall.normal.y) > 0.3f) { noWall++; continue; }
                // la pared debe seguir igual a ambos lados (si no, es un hueco de puerta)
                if (!WallAt(new Vector3(x - 0.9f, 1f, 6f), side, wall.distance) || !WallAt(new Vector3(x + 0.9f, 1f, 6f), side, wall.distance)) { doorway++; continue; }
                bool nearKeep = false;
                foreach (Vector3 k in keepClear) if ((new Vector2(k.x, k.z) - new Vector2(wall.point.x, wall.point.z)).magnitude < 1.5f) { nearKeep = true; break; }
                if (nearKeep) { tooNear++; continue; }

                float floorY = FloorY(wall.point + new Vector3(wall.normal.x, 0f, wall.normal.z) * 0.5f);
                GameObject prefab = prefabs[Random.Range(0, prefabs.Count)];
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                go.name = prefab.name + "_" + (placed + 1).ToString("00");
                go.transform.rotation = Quaternion.LookRotation(wall.normal) * Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f);
                go.transform.position = new Vector3(wall.point.x, 0.05f, wall.point.z);
                Bounds b = RendererBounds(go);
                if (b.size.x > 1.9f || b.size.z > 1.9f) { Object.DestroyImmediate(go); tooBig++; continue; }
                // apoyar en el suelo y separar de la pared según su fondo
                Vector3 shift = new Vector3(0f, floorY - b.min.y, 0f) + new Vector3(wall.normal.x, 0f, wall.normal.z) * (Mathf.Max(b.extents.x, b.extents.z) + 0.1f);
                go.transform.position += shift;
                Physics.SyncTransforms();
                b = RendererBounds(go);

                if (Blocked(go, b, floorY) || !EnoughClearPath(b))
                {
                    Object.DestroyImmediate(go);
                    blocked++;
                    continue;
                }
                if (go.GetComponentInChildren<Collider>() == null) { var bc = go.AddComponent<BoxCollider>(); bc.center = go.transform.InverseTransformPoint(b.center); bc.size = b.size; }
                placed++;
                if (side < 0) lastX0 = x; else lastX1 = x;
            }
        Random.state = keep;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        LastReport = placed + " objetos. Descartados: sin pared=" + noWall + ", hueco de puerta=" + doorway + ", cerca de un interactivo=" + tooNear + ", demasiado grandes=" + tooBig + ", ocupado o tapa el paso=" + blocked;
        Debug.Log("Nivel 1: " + placed + " objetos nuevos en el pasillo. Descartados: sin pared=" + noWall + ", hueco de puerta=" + doorway + ", cerca de un interactivo=" + tooNear + ", demasiado grandes=" + tooBig + ", ocupado o tapa el paso=" + blocked);
    }

    static bool WallAt(Vector3 origin, int side, float expectedDistance)
    {
        if (!Physics.Raycast(origin, Vector3.forward * side, out RaycastHit h, expectedDistance + 0.6f, ~0, QueryTriggerInteraction.Ignore)) return false;
        return Mathf.Abs(h.distance - expectedDistance) < 0.2f;
    }

    static Bounds RendererBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        for (int i = 0; i < rs.Length; i++) { if (i == 0) b = rs[i].bounds; else b.Encapsulate(rs[i].bounds); }
        return b;
    }

    static float FloorY(Vector3 p)
    {
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (h.normal.y > 0.7f) return h.point.y;
        return 0f;
    }

    // ¿se solapa con una pared, un mueble u otro objeto (que no sea el suelo)?
    static bool Blocked(GameObject self, Bounds b, float floorY)
    {
        foreach (Collider c in Physics.OverlapBox(b.center + Vector3.up * 0.05f, b.extents * 0.92f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(self.transform)) continue;
            if (c.bounds.max.y < floorY + 0.12f) continue;   // suelo
            return true;
        }
        return false;
    }

    // El pasillo mide 4 m: debe quedar al menos 2,2 m libres entre el objeto y la pared de enfrente
    static bool EnoughClearPath(Bounds b)
    {
        float z = b.center.z;
        // distancia desde el objeto hasta la pared contraria en la dirección del centro del pasillo
        Vector3 toCenter = new Vector3(0f, 0f, 6f - z).normalized;
        if (!Physics.Raycast(new Vector3(b.center.x, 1f, z), toCenter, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore)) return true;
        return h.distance > 2.2f;
    }

    // ---------------------------------------------------------------- 3. Linterna visible

    [MenuItem("Don't Look Back/Añadir linterna visible a los niveles 1, 2 y 3 (escenas guardadas)")]
    static void VisibleFlashlight()
    {
        if (!CanRun()) return;
        foreach (string path in new[] { Level1, Level2, Level3 })
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool ok = AddViewmodel();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Linterna visible en " + scene.name + ": " + (ok ? "añadida" : "FALLÓ (no hay Flashlight)"));
        }
    }

    static bool AddViewmodel()
    {
        Flashlight fl = Object.FindAnyObjectByType<Flashlight>();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlashlightPrefab);
        if (fl == null || prefab == null) return false;
        Transform old = fl.transform.Find("FlashlightHolder");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        GameObject holder = new GameObject("FlashlightHolder");
        holder.transform.SetParent(fl.transform, false);
        FlashlightViewmodel vm = holder.AddComponent<FlashlightViewmodel>();
        holder.transform.localPosition = vm.restPosition;
        holder.transform.localRotation = Quaternion.Euler(vm.restEuler);

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // el modelo apunta con +Y: se gira para apuntar hacia delante
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        // Resplandor tenue que ilumina el propio modelo (la luz de la linterna sale de la cámara y no lo alcanza)
        GameObject lg = new GameObject("Spill");
        lg.transform.SetParent(holder.transform, false);
        lg.transform.localPosition = new Vector3(0f, 0.07f, -0.05f);
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 0.8f;
        l.intensity = 0.5f;
        l.color = new Color(1f, 0.93f, 0.78f);
        l.shadows = LightShadows.None;

        vm.flashlight = fl;
        vm.model = model.transform;
        vm.spill = l;
        EditorUtility.SetDirty(vm);
        return true;
    }
}
