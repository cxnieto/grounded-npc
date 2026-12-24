using UnityEngine;

/// Follows the janitor from above, and comes closer when somebody is talking.
public class CamRig : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new(0f, 10.5f, -8.2f);

    Vector3 focus;
    float close;
    public Transform Partner { get; set; }
    /// Leaves room for a panel on the right.
    public float Side { get; set; }

    void Start() => focus = Aim;

    Vector3 Aim => Partner ? (target.position + Partner.position) * 0.5f : target.position;

    void LateUpdate()
    {
        float k = 1f - Mathf.Exp(-Time.deltaTime * 6f);
        Vector3 wanted = Aim;
        wanted = new Vector3(Mathf.Clamp(wanted.x, -3.5f, 3.5f) + Side, 0f, Mathf.Clamp(wanted.z, -0.9f, 3.2f));
        focus = Vector3.Lerp(focus, wanted, k);
        close = Mathf.Lerp(close, Partner ? 1f : 0f, k);
        Vector3 at = offset * Mathf.Lerp(1f, 0.72f, close);
        transform.SetPositionAndRotation(focus + at + Vector3.back * close, Quaternion.LookRotation(Vector3.up * 0.6f - at));
    }
}
