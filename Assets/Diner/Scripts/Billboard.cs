using UnityEngine;

[DefaultExecutionOrder(100)]
public class Billboard : MonoBehaviour
{
    public float Tilt { get; set; }
    Transform view;

    /// Stays upright so it never sinks into furniture; the stretch cancels the foreshortening of the high camera.
    void LateUpdate()
    {
        if (!view) { if (!Camera.main) return; view = Camera.main.transform; }
        Vector3 f = view.forward;
        transform.rotation = Quaternion.Euler(0f, view.eulerAngles.y, Tilt);
        transform.localScale = new Vector3(1f, 1f / Mathf.Max(0.3f, new Vector2(f.x, f.z).magnitude), 1f);
    }
}
