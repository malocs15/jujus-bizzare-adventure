using UnityEngine;

// Marqueur à poser sur les sols de sable : marcher dessus fait du bruit (NoiseSystem).
// Un sol sans ce composant (roche, épave) est silencieux. On ne se fie pas au matériau,
// qui changera avec l'habillage du niveau.
public class SandSurface : MonoBehaviour
{
    // Is the ground right under these feet sand? (footstep sounds and dust, S3-M1/S3-M2)
    public static bool Under(Vector3 feet, LayerMask layers)
    {
        return Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 0.8f,
                               layers, QueryTriggerInteraction.Ignore)
               && hit.collider.GetComponentInParent<SandSurface>() != null;
    }
}
