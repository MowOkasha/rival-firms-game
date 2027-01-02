using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// The street behind the building. Only drawn while somebody can see it, which is from the fire escape and the top
    /// of its stairs, so it costs nothing in the office. Cars drive, clouds drift and pigeons fidget.
    /// </summary>
    public class StreetLife : MonoBehaviour
    {
        /// <summary>For pictures taken from outside.</summary>
        public static bool AlwaysShow;

        [SerializeField] public GameObject view;
        [SerializeField] public Transform[] cars = new Transform[0];
        [SerializeField] public float[] speeds = new float[0];
        [SerializeField] public Transform[] clouds = new Transform[0];
        [SerializeField] public Transform[] pigeons = new Transform[0];
        [SerializeField] public float halfLength = 105f;

        private readonly List<float> _pecks = new List<float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AlwaysShow = false;

        private static bool CanSee()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (AlwaysShow || local == null)
            {
                return AlwaysShow;
            }

            Vector3 at = local.transform.position;
            return (at.z > 9.8f && Mathf.Abs(at.x) > 22f) || (at.y > 3.3f && at.z > -3f);
        }

        private void Start()
        {
            foreach (Transform pigeon in pigeons)
            {
                _pecks.Add(pigeon.GetSiblingIndex() * 1.7f);
            }

            view.SetActive(CanSee());
        }

        private void Update()
        {
            bool show = CanSee();
            if (view.activeSelf != show)
            {
                view.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            for (int i = 0; i < cars.Length; i++)
            {
                Vector3 p = cars[i].localPosition;
                p.x += speeds[i] * Time.deltaTime;
                if (Mathf.Abs(p.x) > halfLength)
                {
                    p.x = -Mathf.Sign(speeds[i]) * halfLength;
                }

                cars[i].localPosition = p;
            }

            foreach (Transform cloud in clouds)
            {
                Vector3 p = cloud.localPosition;
                p.x = p.x > 130f ? -130f : p.x + Time.deltaTime * 0.7f;
                cloud.localPosition = p;
            }

            for (int i = 0; i < pigeons.Length; i++)
            {
                // Long pauses, then a few quick pecks.
                float t = Mathf.Repeat(Time.time * 0.9f + _pecks[i], 7f);
                float peck = t < 1.5f ? Mathf.Abs(Mathf.Sin(t * 6.3f)) : 0f;
                Vector3 e = pigeons[i].localEulerAngles;
                pigeons[i].localRotation = Quaternion.Euler(peck * 32f, e.y, 0f);
            }
        }
    }
}
