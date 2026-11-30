using UnityEngine;

// NPC que se golpea la cabeza contra la pared. Va en la raíz del modelo humanoide (el objeto que tiene el Animator),
// de pie y mirando hacia la pared. El Animator reproduce una animación de reposo y este script, después de cada
// fotograma de animación, inclina la columna, el cuello y la cabeza hacia delante en un ciclo repetido:
// se echa hacia atrás despacio, golpea rápido, rebota y vuelve a empezar (cada ciclo dura un poco distinto).
// Todo se ajusta en el Inspector: si no llega a tocar la pared sube "peakAngle" o acerca el modelo a la pared.
public class WallHeadBanger : MonoBehaviour
{
    [Header("Movimiento")]
    [Tooltip("Inclinación total hacia delante en el golpe (grados, repartida entre columna, pecho, cuello y cabeza)")]
    public float peakAngle = 50f;
    [Tooltip("Cuánto se echa hacia atrás antes de golpear (grados)")]
    public float backAngle = 14f;
    [Tooltip("Duración media de un ciclo, en segundos")]
    public float cycleSeconds = 1.6f;
    [Range(0f, 0.5f)]
    [Tooltip("Variación aleatoria de cada ciclo (0,25 = ±25 %) para que no sea un metrónomo")]
    public float cycleJitter = 0.25f;

    [Header("Opcional")]
    [Tooltip("Sonido del golpe (se reproduce en cada impacto). Si está vacío, el golpe es mudo")]
    public AudioSource hitSound;
    [Tooltip("Añade un collider para que el jugador no atraviese al NPC")]
    public bool solid = true;

    // Fases del ciclo (0 a 1): echarse atrás, golpe y rebote
    const float WindUpEnd = 0.62f, StrikeEnd = 0.74f;

    Animator animator;
    Transform[] bones;
    float[] weights;
    float cycleTime, currentCycle;
    bool hitPlayed;

    void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null || !animator.isHuman)
        {
            Debug.LogWarning("WallHeadBanger: '" + name + "' necesita un Animator con un Avatar humanoide.", this);
            enabled = false;
            return;
        }

        // De abajo arriba: cada hueso hereda la inclinación del anterior. El pecho puede no existir en algunos rigs.
        HumanBodyBones[] ids = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head };
        float[] share = { 0.16f, 0.24f, 0.28f, 0.32f };
        bones = new Transform[ids.Length];
        weights = new float[ids.Length];
        float missing = 0f;
        for (int i = 0; i < ids.Length; i++)
        {
            bones[i] = animator.GetBoneTransform(ids[i]);
            if (bones[i] == null) missing += share[i];
            weights[i] = share[i];
        }
        if (missing > 0f)   // el peso de un hueso que no existe se reparte en la cabeza
            weights[ids.Length - 1] += missing;

        if (solid && GetComponentInChildren<Collider>() == null)
        {
            CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = 0.28f;
            capsule.height = 1.8f;
            capsule.center = new Vector3(0f, 0.9f, 0f);
        }

        currentCycle = NextCycleLength();
        cycleTime = Random.value * currentCycle;   // varios NPC no empiezan sincronizados
    }

    // Después de que el Animator coloque el cuerpo, se le suma la inclinación del golpe
    void LateUpdate()
    {
        cycleTime += Time.deltaTime;
        if (cycleTime >= currentCycle)
        {
            cycleTime -= currentCycle;
            currentCycle = NextCycleLength();
            hitPlayed = false;
        }

        float u = cycleTime / currentCycle;
        float angle = Lean(u);
        if (!hitPlayed && u >= StrikeEnd)
        {
            hitPlayed = true;
            if (hitSound != null) hitSound.Play();
        }

        // El eje es el "derecha" del NPC: inclinar sobre él es inclinarse hacia delante, sin depender de los ejes de cada hueso
        Vector3 axis = transform.right;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            bones[i].rotation = Quaternion.AngleAxis(angle * weights[i], axis) * bones[i].rotation;
        }
    }

    // Inclinación en grados según la fase del ciclo: negativa = hacia atrás, positiva = hacia la pared
    float Lean(float u)
    {
        if (u < WindUpEnd)
            return -backAngle * Mathf.SmoothStep(0f, 1f, u / WindUpEnd);

        if (u < StrikeEnd)
        {
            float t = (u - WindUpEnd) / (StrikeEnd - WindUpEnd);
            return Mathf.Lerp(-backAngle, peakAngle, t * t);   // acelera hasta el impacto
        }

        float r = (u - StrikeEnd) / (1f - StrikeEnd);
        float bounce = 1f - (1f - r) * (1f - r);              // rebote rápido que se amortigua
        return Mathf.Lerp(peakAngle, 0f, bounce);
    }

    float NextCycleLength()
    {
        return Mathf.Max(0.5f, cycleSeconds * (1f + Random.Range(-cycleJitter, cycleJitter)));
    }
}
