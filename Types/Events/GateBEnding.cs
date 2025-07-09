using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Events
{
    [Unused]
    public class GateBEnding : GPhysEvent
    {
        private List<GameObject> helicopters = new List<GameObject>();
        private GameObject arm682;
        private float timer = 0f;
        private bool armHasStruck = false;
        private bool crashStarted = false;
        private GameObject crashedHelicopter;
        private Vector3 crashTargetPosition;

        protected override void OnEventStarted()
        {
            for (int i = 0; i < 3; i++)
            {
                var heli = GameObject.CreatePrimitive(PrimitiveType.Cube);
                heli.name = $"Helicopter_{i + 1}";
                heli.transform.position = new Vector3(-10 + i * 10, 30, 0);
                heli.transform.localScale = new Vector3(2, 1, 4);
                helicopters.Add(heli);
            }

            arm682 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm682.name = "682_Arm";
            arm682.transform.position = new Vector3(0, 15, -10);
            arm682.transform.localScale = new Vector3(1, 8, 1);
            arm682.SetActive(false);    

            timer = 0f;
            armHasStruck = false;
            crashStarted = false;
            crashedHelicopter = null;
        }

        protected override void OnEventUpdate(float deltaTime)
        {
            timer += deltaTime;

            if (!armHasStruck && timer > 2f)
            {
                arm682.SetActive(true);
                arm682.transform.position = Vector3.MoveTowards(
                    arm682.transform.position,
                    helicopters[0].transform.position + new Vector3(0, 0, 0),
                    deltaTime * 20f
                );

                if (Vector3.Distance(arm682.transform.position, helicopters[0].transform.position) < 2f)
                {
                    armHasStruck = true;
                    crashStarted = true;
                    crashedHelicopter = helicopters[0];
                    crashTargetPosition = crashedHelicopter.transform.position + new Vector3(0, -30, 0);
                }
            }

            if (crashStarted && crashedHelicopter != null)
            {
                crashedHelicopter.transform.position = Vector3.MoveTowards(
                    crashedHelicopter.transform.position,
                    crashTargetPosition,
                    deltaTime * 25f
                );

                if (crashedHelicopter.transform.position.y <= 0.5f)
                {
                    GameObject.Destroy(crashedHelicopter);
                    crashStarted = false;
                    EndEvent();
                }
            }
        }

        protected override void OnEventEnded()
        {
            foreach (var heli in helicopters)
            {
                if (heli != null) GameObject.Destroy(heli);
            }
            helicopters.Clear();
            if (arm682 != null) GameObject.Destroy(arm682);
        }
    }
}
