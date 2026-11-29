using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;

public class FallingDebris : MonoBehaviour
{
    Rigidbody2D rb = GetComponent<Rigidbody2D>();

    void OnTriggerEnter2D (Collider2D other)
    {
        if (other.tag == "Player")
        {
               
        }
    }
}
