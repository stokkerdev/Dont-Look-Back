using UnityEngine;

// El cajón siniestro del Nivel 2. Cada vez que se usa con E entrega una cabeza humana al inventario
// (se apilan: "Cabeza humana x2"); la primera vez, además, hace desaparecer al NPC que lo señalaba (Peter).
// Va en el objeto del cajón. Reutiliza Interactable: no hace falta añadirlo a mano, se crea al empezar.
// La descripción de la cabeza está en el catálogo de Inventory ("cabeza_humana").
public class HeadDrawer : MonoBehaviour
{
    public const string HeadItem = "cabeza_humana";

    public string prompt = "Abrir cajón";
    public GameObject npcToHide;       // peter_siniestro: se desactiva la primera vez que se usa el cajón

    bool used;

    void Awake()
    {
        Interactable interactable = GetComponent<Interactable>();
        if (interactable == null) interactable = gameObject.AddComponent<Interactable>();
        interactable.prompt = prompt;
        interactable.onInteract.AddListener(Open);
        EnsureSolidCollider();
    }

    void Open()
    {
        Inventory.AddStack(HeadItem);
        if (used) return;
        used = true;
        HideNpc();
    }

    // Peter tiene un cuadro de diálogo que se cierra al salir de su zona; al desactivarlo esa salida no llega, así que se cierra aquí
    void HideNpc()
    {
        if (npcToHide == null) return;
        DialogoNPC dialogue = npcToHide.GetComponent<DialogoNPC>();
        if (dialogue != null && dialogue.panelDialogo != null) dialogue.panelDialogo.SetActive(false);
        npcToHide.SetActive(false);
    }

    // PlayerInteract solo detecta colliders sólidos (ignora triggers). Si el modelo del cajón no trae ninguno, se le crea uno a su medida.
    void EnsureSolidCollider()
    {
        foreach (Collider c in GetComponentsInChildren<Collider>())
            if (!c.isTrigger) return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds world = renderers[0].bounds;
        foreach (Renderer r in renderers) world.Encapsulate(r.bounds);

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        box.center = transform.InverseTransformPoint(world.center);
        Vector3 s = transform.lossyScale;
        box.size = new Vector3(world.size.x / Mathf.Max(s.x, 0.0001f), world.size.y / Mathf.Max(s.y, 0.0001f), world.size.z / Mathf.Max(s.z, 0.0001f));
    }
}
