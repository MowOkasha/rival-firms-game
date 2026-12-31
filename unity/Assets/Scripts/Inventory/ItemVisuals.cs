using UnityEngine;

namespace RivalFirms
{
    /// <summary>Spawns the 3D model for an item from Resources/Items (built by StylePassBuilder).</summary>
    public static class ItemVisuals
    {
        private const string ModelName = "ItemModel";

        /// <summary>Replaces whatever item model is under <paramref name="parent"/>. Returns null when there is no model.</summary>
        public static GameObject Show(Transform parent, ItemType item)
        {
            Transform old = parent.Find(ModelName);
            if (old != null)
            {
                old.name = ModelName + "_Old";
                Object.Destroy(old.gameObject);
            }

            GameObject prefab = item == ItemType.None ? null : Resources.Load<GameObject>("Items/" + item);
            if (prefab == null)
            {
                return null;
            }

            GameObject model = Object.Instantiate(prefab, parent, false);
            model.name = ModelName;
            return model;
        }
    }
}
