using UnityEngine;

namespace RivalFirms
{
    /// <summary>A sign hanging in the air over something worth noticing. Bobs, and turns to whoever is looking.</summary>
    public class FloatingTag : MonoBehaviour
    {
        private const float TurnSpeed = 8f;
        private Vector3 _home;

        private void Start() => _home = transform.position;

        private void LateUpdate()
        {
            transform.position = _home + Vector3.up * (Mathf.Sin(Time.time * 2.4f) * 0.05f);
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            Camera eye = local != null ? local.ViewCamera : null;
            if (eye == null)
            {
                return;
            }

            Vector3 to = eye.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-TurnSpeed * Time.deltaTime));
            }
        }
    }
}
