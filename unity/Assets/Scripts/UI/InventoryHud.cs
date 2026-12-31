using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Bottom-center 2-slot physical inventory HUD (Visible Hand + private Hidden Pocket),
    /// plus Boss Slap hint and active Disguise / Productivity Boost status pills.
    /// </summary>
    public class InventoryHud : MonoBehaviour
    {
        private bool _stylesInitialized;
        private Texture2D _panelBgTex;
        private Texture2D _slotBgTex;
        private Texture2D _pocketBgTex;
        private Texture2D _whiteTex;
        private Texture2D _disguisePillTex;
        private Texture2D _boostPillTex;

        private GUIStyle _panelStyle;
        private GUIStyle _slotCardStyle;
        private GUIStyle _pocketCardStyle;
        private GUIStyle _slotHeaderStyle;
        private GUIStyle _pocketHeaderStyle;
        private GUIStyle _itemNameStyle;
        private GUIStyle _actionHintStyle;
        private GUIStyle _footerHintStyle;
        private GUIStyle _disguisePillStyle;
        private GUIStyle _boostPillStyle;

        private void OnDestroy()
        {
            DestroyTexture(ref _panelBgTex);
            DestroyTexture(ref _slotBgTex);
            DestroyTexture(ref _pocketBgTex);
            DestroyTexture(ref _whiteTex);
            DestroyTexture(ref _disguisePillTex);
            DestroyTexture(ref _boostPillTex);
        }

        private void OnGUI()
        {
            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                return;
            }

            if (NetworkedPlayerController.IsAnyUiModalOpen ||
                (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen))
            {
                return;
            }

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null)
            {
                return;
            }

            PlayerInventory inventory = local.GetComponent<PlayerInventory>();
            if (inventory == null)
            {
                return;
            }

            SlapController slap = local.GetComponent<SlapController>();

            EnsureStyles();

            const float totalWidth = 520f;
            const float barHeight = 96f;
            float baseX = (Screen.width - totalWidth) * 0.5f;
            float baseY = Screen.height - barHeight - 16f;

            // Active status pills above the inventory bar.
            DrawStatusPills(baseX, baseY - 30f, totalWidth, inventory, slap);

            // Main 2-slot inventory container.
            Rect containerRect = new Rect(baseX, baseY, totalWidth, barHeight);
            GUI.Box(containerRect, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(containerRect.x + 10f, containerRect.y + 8f, containerRect.width - 20f, containerRect.height - 14f));
            GUILayout.BeginHorizontal();

            // Left box: VISIBLE HAND
            DrawVisibleHandSlot(inventory.visibleHandItem);

            GUILayout.Space(10f);

            // Right box: HIDDEN POCKET (PRIVATE)
            DrawHiddenPocketSlot(inventory.LocalHiddenPocketItem);

            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            string hint = local.role == FirmRole.Boss
                ? "[F / LMB] Boss Slap   ·   [Q] Swap Hand/Pocket   ·   [G] Drop Held Item"
                : "[Q] Swap Hand/Pocket   ·   [G] Drop Held Item";
            GUILayout.Label(hint, _footerHintStyle);

            GUILayout.EndArea();
        }

        private void DrawStatusPills(float x, float y, float width, PlayerInventory inventory, SlapController slap)
        {
            bool hasDisguise = inventory.disguisedAsFirm != FirmId.None && inventory.DisguiseTimeRemaining > 0f;
            bool hasBoost = slap != null && slap.ProductivityBoostRemaining > 0f;

            if (!hasDisguise && !hasBoost)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(x, y, width, 26f));
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (hasDisguise)
            {
                string firmName = inventory.disguisedAsFirm == FirmId.FirmA ? "FIRM A" : "FIRM B";
                GUILayout.Label(
                    $"DISGUISED AS {firmName} ({Mathf.CeilToInt(inventory.DisguiseTimeRemaining)}s)",
                    _disguisePillStyle,
                    GUILayout.Height(22f));
            }

            if (hasDisguise && hasBoost)
            {
                GUILayout.Space(8f);
            }

            if (hasBoost)
            {
                GUILayout.Label(
                    $"PRODUCTIVITY BOOST +25% ({Mathf.CeilToInt(slap.ProductivityBoostRemaining)}s)",
                    _boostPillStyle,
                    GUILayout.Height(22f));
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawVisibleHandSlot(ItemType item)
        {
            GUILayout.BeginVertical(_slotCardStyle, GUILayout.Width(245f), GUILayout.Height(62f));
            GUILayout.Label("VISIBLE HAND", _slotHeaderStyle);

            GUILayout.BeginHorizontal();
            DrawColorSwatch(item);
            GUILayout.Space(6f);

            GUILayout.BeginVertical();
            GUILayout.Label(ItemMetadata.GetDisplayName(item), _itemNameStyle);

            string actions = item == ItemType.None
                ? "Look at an item + [E] to pick up"
                : (item == ItemType.TempDisguiseBadge ? "[G] Drop   [R] Use Disguise" : "[G] Drop");
            GUILayout.Label(actions, _actionHintStyle);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawHiddenPocketSlot(ItemType item)
        {
            GUILayout.BeginVertical(_pocketCardStyle, GUILayout.Width(245f), GUILayout.Height(62f));
            GUILayout.Label("HIDDEN POCKET (PRIVATE)", _pocketHeaderStyle);

            GUILayout.BeginHorizontal();
            DrawColorSwatch(item);
            GUILayout.Space(6f);

            GUILayout.BeginVertical();
            GUILayout.Label(ItemMetadata.GetDisplayName(item), _itemNameStyle);
            GUILayout.Label(item == ItemType.None ? "Small contraband only · [Q] Swap" : "[Q] Swap to Hand", _actionHintStyle);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawColorSwatch(ItemType item)
        {
            Rect swatchRect = GUILayoutUtility.GetRect(24f, 24f, GUILayout.Width(24f), GUILayout.Height(24f));
            Color prevColor = GUI.color;
            GUI.color = ItemMetadata.GetItemColor(item);
            GUI.DrawTexture(swatchRect, _whiteTex);
            GUI.color = prevColor;
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _panelBgTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.90f));
            _slotBgTex = MakeSolidTexture(new Color(0.14f, 0.17f, 0.23f, 0.96f));
            _pocketBgTex = MakeSolidTexture(new Color(0.16f, 0.13f, 0.22f, 0.96f));
            _whiteTex = MakeSolidTexture(Color.white);
            _disguisePillTex = MakeSolidTexture(new Color(0.11f, 0.48f, 0.46f, 0.95f));
            _boostPillTex = MakeSolidTexture(new Color(0.14f, 0.50f, 0.26f, 0.95f));

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelBgTex;

            _slotCardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(8, 8, 5, 5)
            };
            _slotCardStyle.normal.background = _slotBgTex;

            _pocketCardStyle = new GUIStyle(_slotCardStyle);
            _pocketCardStyle.normal.background = _pocketBgTex;

            _slotHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold
            };
            _slotHeaderStyle.normal.textColor = new Color(0.65f, 0.80f, 0.98f, 1f);

            _pocketHeaderStyle = new GUIStyle(_slotHeaderStyle);
            _pocketHeaderStyle.normal.textColor = new Color(0.84f, 0.68f, 1f, 1f);

            _itemNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            _itemNameStyle.normal.textColor = Color.white;

            _actionHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10
            };
            _actionHintStyle.normal.textColor = new Color(0.75f, 0.80f, 0.88f, 1f);

            _footerHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter
            };
            _footerHintStyle.normal.textColor = new Color(0.82f, 0.87f, 0.94f, 1f);

            _disguisePillStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(10, 10, 2, 2)
            };
            _disguisePillStyle.normal.background = _disguisePillTex;
            _disguisePillStyle.normal.textColor = Color.white;

            _boostPillStyle = new GUIStyle(_disguisePillStyle);
            _boostPillStyle.normal.background = _boostPillTex;

            _stylesInitialized = true;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static void DestroyTexture(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
