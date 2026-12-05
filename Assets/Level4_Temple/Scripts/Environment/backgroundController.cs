using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
public class backgroundController : MonoBehaviour
{
    private float startPos;
    public GameObject cam;
    public float parallaxEffect;
    // Start is called before the first frame update
    void Start()
    {
        startPos = transform.position.x; // startPos contains the horizontal starting pos (wow) of the background.
    }

    // Update is called once per frame
    void LateUpdate()
    {
        // range from 0 to 1. 0 moves with the camera, 1 stays fixed, and in between values
        // move slower
        float distance = cam.transform.position.x * parallaxEffect;

        transform.position = new Vector3(startPos + distance, transform.position.y, transform.position.z);
    }
}
