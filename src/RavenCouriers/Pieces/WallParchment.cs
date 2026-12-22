using RavenCouriers.Items;
using UnityEngine;

namespace RavenCouriers.Pieces
{
    // ZDO-backed wall notice. Any player can read it. Writing, locking, and unlocking
    // require ward/build access (PrivateArea.CheckAccess).
    internal sealed class WallParchment : MonoBehaviour, Interactable, Hoverable
    {
        internal const string TextKey = "rc_wp_text";
        internal const string TitleKey = "rc_wp_title";
        internal const string SignerKey = "rc_wp_signer";
        internal const string LockedKey = "rc_wp_locked";
        internal const string SealColorKey = "rc_wp_seal_color";
        internal const string SealEmblemKey = "rc_wp_seal_emblem";
        internal const int MaxTextLength = 2000;
        internal const int MaxTitleLength = 48;
        internal const int MaxSignerLength = 64;
        internal const string BlankName = "Blank Parchment";

        private ZNetView _nview;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
        }

        private ZDO GetZdo()
        {
            if (_nview == null) _nview = GetComponent<ZNetView>();
            return _nview != null && _nview.IsValid() ? _nview.GetZDO() : null;
        }

        internal static string ClampText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length <= MaxTextLength ? text : text.Substring(0, MaxTextLength);
        }

        internal static string ClampTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            return title.Length <= MaxTitleLength ? title : title.Substring(0, MaxTitleLength);
        }

        internal static string ClampSigner(string signer)
        {
            if (string.IsNullOrEmpty(signer)) return "";
            return signer.Length <= MaxSignerLength ? signer : signer.Substring(0, MaxSignerLength);
        }

        internal string GetText()
        {
            ZDO zdo = GetZdo();
            return zdo != null ? (zdo.GetString(TextKey, "") ?? "") : "";
        }

        internal string GetTitle()
        {
            ZDO zdo = GetZdo();
            string title = zdo != null ? zdo.GetString(TitleKey, "") : "";
            return ClampTitle(title).Trim();
        }

        internal string GetSigner()
        {
            ZDO zdo = GetZdo();
            return zdo != null ? (zdo.GetString(SignerKey, "") ?? "") : "";
        }

        internal bool IsLocked()
        {
            ZDO zdo = GetZdo();
            return zdo != null && zdo.GetInt(LockedKey, 0) == 1;
        }

        internal string GetSealColorId()
        {
            ZDO zdo = GetZdo();
            return WaxSealCatalog.NormalizeColorId(zdo != null ? zdo.GetString(SealColorKey, "") : "");
        }

        internal string GetSealEmblemId()
        {
            ZDO zdo = GetZdo();
            return WaxSealCatalog.NormalizeEmblemId(zdo != null ? zdo.GetString(SealEmblemKey, "") : "");
        }

        internal string GetDisplayName()
        {
            string title = GetTitle();
            if (title.Length > 0) return title;

            string text = GetText();
            if (!string.IsNullOrEmpty(text))
            {
                string[] lines = text.Replace("\r", "").Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0) continue;
                    if (line.Length <= MaxTitleLength) return line;
                    return line.Substring(0, MaxTitleLength - 3).TrimEnd() + "...";
                }
            }
            return BlankName;
        }

        internal bool HasBuildAccess(bool flash)
        {
            return PrivateArea.CheckAccess(transform.position, 0f, flash);
        }

        internal bool CanEdit()
        {
            return !IsLocked() && HasBuildAccess(false);
        }

        private ZDO EnsureOwnedZdo()
        {
            if (_nview == null) _nview = GetComponent<ZNetView>();
            if (_nview == null || !_nview.IsValid()) return null;
            if (!_nview.IsOwner()) _nview.ClaimOwnership();
            return _nview.GetZDO();
        }

        internal void SaveText(string text)
        {
            if (IsLocked() || !HasBuildAccess(false)) return;
            ZDO zdo = EnsureOwnedZdo();
            if (zdo == null) return;
            zdo.Set(TextKey, ClampText(text));
        }

        internal void SetLocked(bool locked, string signer, string colorId, string emblemId)
        {
            if (!HasBuildAccess(false)) return;
            ZDO zdo = EnsureOwnedZdo();
            if (zdo == null) return;

            if (locked)
            {
                zdo.Set(SignerKey, ClampSigner(signer));
                zdo.Set(SealColorKey, WaxSealCatalog.NormalizeColorId(colorId));
                zdo.Set(SealEmblemKey, WaxSealCatalog.NormalizeEmblemId(emblemId));
                zdo.Set(LockedKey, 1);
            }
            else
            {
                zdo.Set(SignerKey, "");
                zdo.Set(LockedKey, 0);
            }
        }

        public string GetHoverName()
        {
            return GetDisplayName();
        }

        public float GetHoverOffset()
        {
            return 0f;
        }

        public string GetHoverText()
        {
            bool editable = CanEdit();
            string prompt = editable ? "[E] Write" : "[E] Read";
            string lockedTag = IsLocked() ? " (Locked)" : "";
            return $"{GetDisplayName()}{lockedTag}\n{prompt}";
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || alt) return false;
            if (!(user is Player) || user != Player.m_localPlayer) return false;

            LetterEditor.OpenWallParchment(this);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }
    }
}
