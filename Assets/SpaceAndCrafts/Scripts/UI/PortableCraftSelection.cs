using System;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceAndCrafts.UI
{
    /// <summary>Pause-menu selection for assembled portable field crafts.</summary>
    public sealed class PortableCraftSelection : MonoBehaviour
    {
        private static readonly string[] Ids = { "rainbow_windcloth_lift", "rainbow_spring_span",
            RainbowFieldPairInventions.SlingId, RainbowFieldPairInventions.JetId, RainbowFieldPairInventions.PrismId, RainbowMagnetReel.Id, "rainbow_iron_puck", RainbowPortableIronSocket.Id };
        private static readonly string[] Names = { "Windcloth Lift", "Spring Span", "Elastic Sling", "Pressure Jet", "Prism Beacon", "Magnet Reel", "Iron Puck", "Iron Socket" };
        private static readonly string[] Hints = { "Launch upward", "Place across a gap", "Place on land to bounce", "Place, aim and spray", "Place and spray to light", "Place near iron to pull", "Water pushes, reels pull", "Dock a puck to power it" };
        private GameObject card;
        private readonly Button[] choices = new Button[6];
        private Button back, remove, relocate;
        private Text help;
        private int mode, page, selected;
        private RainbowPortableCraftKit Kit => FindAnyObjectByType<RainbowPortableCraftKit>();
        private Action close;
        private Action<string> place;
        public bool IsOpen => card != null && card.activeSelf;

        public void Initialize(Transform parent, Action onClose, Action<string> onPlace)
        {
            close = onClose;
            place = onPlace;
            var panel = RuntimeUiFactory.RoundedCard(parent, "PortableCraftCard",
                new Vector2(.18f,.10f), new Vector2(.82f,.90f), RuntimeUiFactory.NavyDeep,
                RuntimeUiFactory.SkyCyan, addShadow: true);
            card = panel.gameObject;
            var title = RuntimeUiFactory.Label(panel, "Title", "PORTABLE CRAFTS", 32,
                FontStyle.Bold, RuntimeUiFactory.WarmGold, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(.05f,.83f);
            title.rectTransform.anchorMax = new Vector2(.95f,.97f);
            help = RuntimeUiFactory.Label(panel, "Help", "Choose an assembled craft. Discover material pairs at the field table.", 19,
                FontStyle.Normal, RuntimeUiFactory.InkLight, TextAnchor.MiddleCenter);
            help.rectTransform.anchorMin = new Vector2(.06f,.70f);
            help.rectTransform.anchorMax = new Vector2(.94f,.82f);
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                float y = .60f - i * .084f;
                choices[i] = RuntimeUiFactory.MakeButton(panel, Names[i], Names[i],
                    new Vector2(.08f,y), new Vector2(.92f,y+.072f), Vector2.zero, Vector2.zero,
                    RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 18);
                choices[i].onClick.AddListener(() => Choose(index));
            }
            remove = RuntimeUiFactory.MakeButton(panel, "Remove", "REMOVE LAST",
                new Vector2(.05f,.03f), new Vector2(.32f,.14f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 17);
            remove.onClick.AddListener(ManageButton);
            relocate = RuntimeUiFactory.MakeButton(panel, "Relocate", "MOVE LAST",
                new Vector2(.34f,.03f), new Vector2(.65f,.14f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 17);
            relocate.onClick.AddListener(NextPage);
            back = RuntimeUiFactory.MakeButton(panel, "Back", "BACK",
                new Vector2(.67f,.03f), new Vector2(.95f,.14f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.CoralCta, Color.white, 18);
            back.onClick.AddListener(Back);
            card.SetActive(false);
        }

        public void Open()
        {
            if (card == null) return;
            mode = 0; page = 0;
            help.text = "Choose a craft. Aim at open ground and confirm when the preview is valid.";
            remove.GetComponentInChildren<Text>().text = "MANAGE PLACED";
            back.GetComponentInChildren<Text>().text = "BACK";
            var kit = FindAnyObjectByType<RainbowPortableCraftKit>();
            remove.gameObject.SetActive(true);
            remove.interactable = kit != null && kit.CanRemovePlacement;
            relocate.gameObject.SetActive(true);
            relocate.GetComponentInChildren<Text>().text = "NEXT PAGE";
            relocate.interactable = Ids.Length > choices.Length;
            card.SetActive(true);
            RenderChoices();
        }

        private void RenderChoices()
        {
            var session = FindAnyObjectByType<LevelSession>();
            GameObject focus = null;
            for (int i = 0; i < choices.Length; i++)
            {
                int index = page * choices.Length + i;
                bool exists = index < Ids.Length;
                choices[i].gameObject.SetActive(exists);
                if (!exists) continue;
                bool owned = RainbowPortableCraftKit.IsUnlocked(Ids[index], session);
                choices[i].interactable = owned;
                choices[i].GetComponentInChildren<Text>().text = Names[index] + (owned ? " - " + Hints[index] : " - Assemble first");
                if (owned && focus == null) focus = choices[i].gameObject;
            }
            RuntimeUiFactory.ConfigureDirectionalNavigation(card.transform);
            EventSystem.current?.SetSelectedGameObject(focus != null ? focus : back.gameObject);
        }

        private static string DisplayName(string id)
        {
            int i = Array.IndexOf(Ids, id);
            return i >= 0 ? Names[i] : "Craft";
        }

        private void Choose(int index)
        {
            if (mode == 0) { place?.Invoke(Ids[page * choices.Length + index]); return; }
            if (mode == 1)
            {
                selected = page * choices.Length + index;
                mode = 2;
                RenderManage();
            }
            else if (mode == 2)
            {
                if (index == 0) place?.Invoke(RainbowPortableCraftKit.RelocateCommandPrefix + selected);
                else if (index == 1) { mode = 3; RenderManage(); }
            }
        }

        private void ManageButton()
        {
            if (mode == 0) { mode = 1; page = 0; RenderManage(); }
            else if (mode == 1) { page = Mathf.Max(0, page - 1); RenderManage(); }
            else if (mode == 3)
            {
                var kit = Kit;
                bool removed = kit != null && kit.RemovePlacementAt(selected);
                mode = 1;
                page = Mathf.Min(page, Mathf.Max(0, ((kit != null ? kit.ManagedCount : 0) - 1) / choices.Length));
                RenderManage();
                if (!removed) help.text = "Could not remove the craft. Try again.";
            }
        }

        private void NextPage()
        {
            if (mode == 0)
            {
                page = (page + 1) % Mathf.CeilToInt(Ids.Length / (float)choices.Length);
                help.text = "Choose a craft. Page " + (page + 1) + ".";
                RenderChoices();
                return;
            }
            if (mode != 1) return;
            var kit = Kit;
            if (kit != null && (page + 1) * choices.Length < kit.ManagedCount) page++;
            RenderManage();
        }

        private void RenderManage()
        {
            var kit = Kit;
            var motor = FindAnyObjectByType<SpaceAndCrafts.Player.SplatMotor>();
            int count = kit != null ? kit.ManagedCount : 0;
            help.text = mode == 1 ? "Select a placed craft. Page " + (page + 1)
                : mode == 2 ? DisplayName(kit != null ? kit.PlacementIdAt(selected) : null) + " - Choose an action."
                : "Remove this placement? Its recipe stays unlocked.";
            remove.gameObject.SetActive(mode == 1 || mode == 3);
            relocate.gameObject.SetActive(mode == 1);
            remove.GetComponentInChildren<Text>().text = mode == 3 ? "CONFIRM REMOVE" : "PREVIOUS";
            relocate.GetComponentInChildren<Text>().text = "NEXT";
            remove.interactable = mode == 3 || page > 0;
            relocate.interactable = (page + 1) * choices.Length < count;
            back.GetComponentInChildren<Text>().text = "BACK";
            for (int i = 0; i < choices.Length; i++)
            {
                int index = page * choices.Length + i;
                bool show = mode == 1 ? index < count : mode == 2 && i < 2;
                choices[i].gameObject.SetActive(show);
                if (!show) continue;
                choices[i].interactable = true;
                choices[i].GetComponentInChildren<Text>().text = mode == 1
                    ? (index + 1) + ". " + DisplayName(kit.PlacementIdAt(index)) + " - "
                        + Vector3.Distance(kit.PlacementPositionAt(index), (motor != null ? motor.transform.position : Vector3.zero)).ToString("F0") + " m"
                    : i == 0 ? "MOVE" : "REMOVE";
            }
            RuntimeUiFactory.ConfigureDirectionalNavigation(card.transform);
            GameObject focus = choices[0].gameObject.activeSelf ? choices[0].gameObject : remove.gameObject;
            EventSystem.current?.SetSelectedGameObject(focus);
        }

        private void Back()
        {
            if (mode != 0)
            {
                if (mode == 3) { mode = 2; RenderManage(); }
                else if (mode == 2) { mode = 1; RenderManage(); }
                else Open();
                return;
            }
            close?.Invoke();
        }

        public void Hide() { if (card != null) card.SetActive(false); }
    }
}
