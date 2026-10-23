using UnityEngine;

/// <summary>
/// Test rotation that uses scaled game time, so slow motion is immediately visible.
/// Remove the test objects when the actual player/enemies are ready.
/// </summary>
[DisallowMultipleComponent]
public sealed class SuperhotTimeTestMotion : MonoBehaviour
{
    [SerializeField] private Vector3 degreesPerSecond = new Vector3(0f, 150f, 0f);

    private void Update()
    {
        transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
