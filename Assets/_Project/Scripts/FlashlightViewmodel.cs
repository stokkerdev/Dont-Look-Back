using UnityEngine;

// La linterna que se ve en pantalla (abajo a la derecha, en la mano del jugador). Es solo visual: la luz y la batería
// las gestiona Flashlight. Va en un objeto hijo de la cámara (lo crea el menú de Editor) con el modelo del pack como hijo.
//  - Se oculta mientras no se tiene la linterna y cuando hay un panel abierto (inventario, documentos).
//  - Balancea al caminar y se retrasa un poco al girar la cámara, como un objeto con peso.
//  - Se baja y se inclina si hay una pared pegada, para no atravesarla.
//  - Apagada: baja un poco y se apaga su brillo. Encendida: un resplandor suave ilumina el propio modelo.
public class FlashlightViewmodel : MonoBehaviour
{
    public Flashlight flashlight;                 // se busca en la cámara si está vacío
    public Transform model;                       // hijo con el modelo (apunta con su eje +Y hacia delante; el menú ya lo gira)
    public Light spill;                           // luz tenue que ilumina el modelo cuando está encendida (opcional)
    public Vector3 restPosition = new Vector3(0.17f, -0.125f, 0.42f);  // respecto a la cámara (dentro de pantalla y casi fuera del cono de luz)
    public Vector3 restEuler = new Vector3(-2f, -9f, 0f);              // un poco hacia el centro de la pantalla
    public float wallDistance = 0.75f;            // por debajo de esta distancia a la pared empieza a bajar

    Renderer[] renderers;
    MaterialPropertyBlock block;
    Color[] emission;
    CharacterController body;
    Transform cam;
    float bobTime, lastYaw, lastPitch, wallLift, offLift;
    Vector2 sway;
    bool visible = true;

    void Start()
    {
        cam = transform.parent;
        if (flashlight == null && cam != null) flashlight = cam.GetComponent<Flashlight>();
        body = GetComponentInParent<CharacterController>();
        renderers = GetComponentsInChildren<Renderer>(true);
        block = new MaterialPropertyBlock();
        emission = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Material m = renderers[i].sharedMaterial;
            emission[i] = m != null && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // nunca proyecta sombra sobre la escena
            renderers[i].receiveShadows = false;
        }
        lastYaw = cam != null ? cam.eulerAngles.y : 0f;
        lastPitch = cam != null ? cam.eulerAngles.x : 0f;
    }

    void LateUpdate()
    {
        if (flashlight == null || cam == null) return;
        bool show = flashlight.hasFlashlight && !UIState.PanelOpen;
        if (show != visible) { visible = show; SetVisible(show); }
        if (!show) return;

        bool on = flashlight.IsOn;
        float dt = Time.deltaTime;

        // Balanceo al caminar (según la velocidad real)
        float speed = body != null ? new Vector2(body.velocity.x, body.velocity.z).magnitude : 0f;
        bobTime += dt * Mathf.Lerp(0f, 9f, Mathf.Clamp01(speed / 3f));
        Vector3 bob = new Vector3(Mathf.Cos(bobTime * 0.5f) * 0.006f, Mathf.Sin(bobTime) * 0.007f, 0f) * Mathf.Clamp01(speed / 3f);

        // Retraso al girar: la linterna se queda un instante atrás y vuelve
        float yaw = cam.eulerAngles.y, pitch = cam.eulerAngles.x;
        Vector2 turn = new Vector2(Mathf.DeltaAngle(lastYaw, yaw), Mathf.DeltaAngle(lastPitch, pitch));
        lastYaw = yaw; lastPitch = pitch;
        sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(turn * -0.35f, 5f), 1f - Mathf.Exp(-10f * dt));

        // Pared pegada: se baja y se inclina
        float target = 0f;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, wallDistance, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<CharacterController>() == null)
            target = Mathf.Clamp01((wallDistance - hit.distance) / (wallDistance - 0.25f));
        wallLift = Mathf.MoveTowards(wallLift, target, dt * 4f);
        offLift = Mathf.MoveTowards(offLift, on ? 0f : 1f, dt * 3f);

        Vector3 pos = restPosition + bob + new Vector3(0f, -0.10f * wallLift - 0.03f * offLift, -0.10f * wallLift);
        Quaternion rot = Quaternion.Euler(restEuler.x + sway.y + 28f * wallLift + 6f * offLift, restEuler.y + sway.x, restEuler.z);
        transform.localPosition = Vector3.Lerp(transform.localPosition, pos, 1f - Mathf.Exp(-14f * dt));
        transform.localRotation = Quaternion.Slerp(transform.localRotation, rot, 1f - Mathf.Exp(-14f * dt));

        if (spill != null) spill.enabled = on;
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].GetPropertyBlock(block);
            block.SetColor("_EmissionColor", on ? emission[i] : Color.black);   // sin brillo cuando está apagada
            renderers[i].SetPropertyBlock(block);
        }
    }

    void SetVisible(bool v)
    {
        foreach (Renderer r in renderers) if (r != null) r.enabled = v;
        if (spill != null && !v) spill.enabled = false;
    }
}
