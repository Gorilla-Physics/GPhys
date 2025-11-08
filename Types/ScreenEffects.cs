using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class ScreenEffects : MonoBehaviour
    {
        private static ScreenEffects Instance;

        public static ScreenEffects GetInstance()
        {
            if (Instance == null)
            {
                var obj = new GameObject("ScreenEffects");
                Instance = obj.AddComponent<ScreenEffects>();
                DontDestroyOnLoad(obj);
            }
            return Instance;
        }

        public static ScreenEffects I => GetInstance();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this.gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(this.gameObject);
        }

        public void FlashScreen(float duration, Color color)
        {
            StartCoroutine(FlashAllCameras(duration, color));
        }

        private IEnumerator FlashAllCameras(float duration, Color color)
        {
            var cameras = Camera.allCameras;
            var overlays = new GameObject[cameras.Length];

            for (int i = 0; i < cameras.Length; i++)
            {
                var cam = cameras[i];

                var overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
                overlay.name = "FlashOverlay";
                overlay.transform.SetParent(cam.transform);
                overlay.transform.localPosition = new Vector3(0, 0, 0.5f);
                overlay.transform.localRotation = Quaternion.identity;
                overlay.transform.localScale = new Vector3(3f, 3f, 1f);

                Destroy(overlay.GetComponent<Collider>());

                var mat = new Material(Shader.Find("GUI/Text Shader"));
                mat.color = color;
                overlay.GetComponent<MeshRenderer>().material = mat;

                overlays[i] = overlay;

                StartCoroutine(FadeOutOverlay(mat, duration));
            }

            yield return new WaitForSeconds(duration);

            for (int i = 0; i < overlays.Length; i++)
            {
                if (overlays[i] != null)
                    Destroy(overlays[i]);
            }
        }

        private IEnumerator FadeOutOverlay(Material mat, float duration)
        {
            float startTime = Time.time;
            while (Time.time - startTime < duration)
            {
                float t = (Time.time - startTime) / duration;
                float alpha = Mathf.Lerp(1f, 0f, t);
                mat.color = new Color(mat.color.r, mat.color.g, mat.color.b, alpha);
                yield return null;
            }
        }
    }
}