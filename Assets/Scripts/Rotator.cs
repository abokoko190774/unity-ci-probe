using UnityEngine;

public class Rotator : MonoBehaviour
{
    void Update()
    {
        transform.Rotate(new Vector3(20f, 40f, 10f) * Time.deltaTime);
    }
}
