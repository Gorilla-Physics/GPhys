// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using UnityEngine;
using YuetilitySoftbody;

namespace YuetilitySoftbody
{
    public class SimpleController : MonoBehaviour
    {
        public float JumpFactor = 50f;
        public float RollFactor = 50f;

        private Rigidbody rigid;
        private float counter = 1f;

        void Start()
        {
            rigid = GetComponent<Rigidbody>();
        }

        void Update()
        {
            counter -= Time.deltaTime;

            if (counter < 0)
                counter = 0;

            if (Input.GetButton("Jump") && counter <= 0)
            {
                rigid.AddForce(Vector3.up * JumpFactor);
                counter = 1f;
            }

            rigid.AddTorque(Vector3.forward * RollFactor * -Input.GetAxis("Horizontal"));
            rigid.AddTorque(Vector3.right * RollFactor * Input.GetAxis("Vertical"));
        }
    }
}