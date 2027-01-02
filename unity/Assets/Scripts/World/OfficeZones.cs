using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Which part of the "Across the Hall" floor a position is in.
    /// The QA playground has its own layout, so every zone matches there.
    /// </summary>
    public static class OfficeZones
    {
        private const float OfficeWallX = 7f;
        private const float BackWallZ = 10f;
        private const float UpstairsY = 3.3f;
        private const string PlaygroundSceneName = "TestingPlayground";

        public static bool IsInsideOffice(FirmId firm, Vector3 position)
        {
            if (IsPlayground())
            {
                return true;
            }

            if (position.z > BackWallZ || IsUpstairs(position))
            {
                return false;
            }

            return firm switch
            {
                FirmId.FirmA => position.x < -OfficeWallX,
                FirmId.FirmB => position.x > OfficeWallX,
                _ => false
            };
        }

        /// <summary>On the empty floor above, or most of the way up to it.</summary>
        public static bool IsUpstairs(Vector3 position) => !IsPlayground() && position.y > UpstairsY;

        public static bool IsInNeutralZone(Vector3 position)
        {
            return IsPlayground() || (Mathf.Abs(position.x) <= OfficeWallX && Mathf.Abs(position.z) <= BackWallZ && !IsUpstairs(position));
        }

        private static bool IsPlayground()
        {
            return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == PlaygroundSceneName;
        }
    }
}
