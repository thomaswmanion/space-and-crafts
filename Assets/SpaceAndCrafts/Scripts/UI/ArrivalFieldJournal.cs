using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpaceAndCrafts.UI
{
    /// <summary>Pause-menu field notes for the current Rainbow Kingdom session.</summary>
    public sealed class ArrivalFieldJournal
    {
        private readonly RectTransform _card;
        private readonly UnityEngine.UI.Text _heading;
        private readonly UnityEngine.UI.Text _body;
        private readonly UnityEngine.UI.Button _previous;
        private readonly UnityEngine.UI.Button _next;
        private readonly UnityEngine.UI.Button _back;
        private readonly UnityEngine.UI.Button _track;
        private readonly UnityEngine.UI.Button[] _choices = new UnityEngine.UI.Button[5];
        private int _selected = -1;
        private struct Entry
        {
            public string Id, Name, Hint;
            public Entry(string id, string name, string hint) { Id = id; Name = name; Hint = hint; }
        }
        private static readonly Entry[][] Entries = {
            new[] {
                new Entry("arrival_meadow_windwheel", "Meadow Windwheel", "Explore the meadow"),
                new Entry("arrival_meadow_overlook", "Paperwind Overlook", "Reach the deck"),
                new Entry(CreekSurveyStation.RewardId, "Creek Survey", "Use the creek compass"),
                new Entry(RainbowWaterGarden.WonderId, "Water Garden", "Spray the blooms"),
                new Entry(CreekWindChart.RewardId, "Creek Wind Chart", "Power the vane") },
            new[] {
                new Entry(MeadowFoldTrail.RewardId, "Meadow Fold Trail", "Fold the signs"),
                new Entry("arrival_signal_vesper", "Vesper signals", "Repair the posts"),
                new Entry(MeadowKiteExcursion.RewardId, "Meadow Kite", "Visit the ridge benches"),
                new Entry("arrival_castle_press_3", "Castle banners", "Ground-pound the presses"),
                new Entry(CastleMosaicPuzzle.RewardId, "Castle Mosaic", "Clean and restore the panel") },
            new[] {
                new Entry(RainbowTurbineSurvey.RewardId, "Turbine Survey", "Spray the inlets"),
                new Entry(RainbowPressureLab.RewardId, "Pressure Routing Lab", "Route the valves"),
                new Entry(RainbowBalanceGarden.RewardId, "Balance Garden", "Weigh the lever"),
                new Entry(RainbowPrismSurveyDial.RewardId, "Prism Survey Dial", "Light a placed beacon") },
            new[] {
                new Entry(RainbowFieldSupplyExpedition.RewardId, "Field Supply", "Deliver the kit"),
                new Entry(RainbowMagnetGarden.RewardId, "Magnet Garden", "Dock the iron"),
                new Entry(RainbowSignalRelay.RewardId, "Signal Meadow", "Power the relay"),
                new Entry(RainbowPulleyYard.RewardId, "Pulley Yard", "Lift the parcel"),
                new Entry(RainbowSpectrumTerrace.RewardId, "Spectrum Terrace", "Place and spray a Prism Beacon") },
            new[] { new Entry(RainbowLostCourier.RewardId, "Lost Courier", "Repair and escort the craft"),
                new Entry(RainbowSummitWindSurvey.RewardId, "Summit Wind Survey", "Use a Lift or cross a Span at the wind stations"),
                new Entry(RainbowSailLab.RewardId, "Sail Cart Lab", "Compare three sail angles"),
                new Entry(RainbowCounterweightCrossing.RewardId, "Counterweight Crossing", "Balance the bridge") }
        };
        private Entry[] PageEntries => _page == 2 ? Entries[0] : _page == 3 ? Entries[1]
            : _page == 5 ? Entries[2] : _page == 6 ? Entries[3] : _page == 7 ? Entries[4] : null;
        private int _page;
        private int _width;
        private int _height;

        public bool IsOpen => _card.gameObject.activeSelf;

        public ArrivalFieldJournal(Transform parent, System.Action close, System.Action resume)
        {
            _card = RuntimeUiFactory.RoundedCard(parent, "ArrivalFieldJournal", Vector2.zero, Vector2.one,
                RuntimeUiFactory.NavyDeep, RuntimeUiFactory.SkyCyan);
            var title = RuntimeUiFactory.Label(_card, "Title", "RAINBOW FIELD JOURNAL", 30,
                FontStyle.Bold, RuntimeUiFactory.WarmGold, TextAnchor.MiddleCenter);
            Anchors(title.rectTransform, 0.05f, 0.86f, 0.95f, 0.97f);
            _heading = RuntimeUiFactory.Label(_card, "PageTitle", "", 19, FontStyle.Bold,
                RuntimeUiFactory.SkyCyan, TextAnchor.MiddleCenter);
            Anchors(_heading.rectTransform, 0.06f, 0.76f, 0.94f, 0.85f);
            _body = RuntimeUiFactory.Label(_card, "Notes", "", 22, FontStyle.Normal,
                RuntimeUiFactory.InkLight, TextAnchor.UpperLeft);
            Anchors(_body.rectTransform, 0.09f, 0.25f, 0.91f, 0.74f);
            RuntimeUiFactory.SetBestFit(_body, 13, 22);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Truncate;
            _previous = RuntimeUiFactory.MakeButton(_card, "PreviousPage", "PREVIOUS",
                new Vector2(0.06f, 0.14f), new Vector2(0.48f, 0.23f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 16);
            _next = RuntimeUiFactory.MakeButton(_card, "NextPage", "NEXT",
                new Vector2(0.52f, 0.14f), new Vector2(0.94f, 0.23f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 16);
            _back = RuntimeUiFactory.MakeButton(_card, "JournalBack", "BACK TO PAUSE",
                new Vector2(0.52f, 0.03f), new Vector2(0.94f, 0.12f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.CoralCta, Color.white, 16);
            _track = RuntimeUiFactory.MakeButton(_card, "TrackDiscovery", "TRACK SELECTED",
                new Vector2(0.06f, 0.03f), new Vector2(0.48f, 0.12f), Vector2.zero, Vector2.zero,
                RuntimeUiFactory.NavyElevated, RuntimeUiFactory.SkyCyan, 16);
            _track.onClick.AddListener(() => {
                var entries = PageEntries;
                if (entries != null && _selected >= 0 && _selected < entries.Length
                    && ArrivalJournalTracker.Track(entries[_selected].Id, entries[_selected].Name)) resume();
            });
            for (int i = 0; i < _choices.Length; i++)
            {
                int index = i;
                float top = .74f - i * .098f;
                _choices[i] = RuntimeUiFactory.MakeButton(_card, "Discovery" + i, "",
                    new Vector2(.08f, top - .089f), new Vector2(.92f, top), Vector2.zero, Vector2.zero,
                    RuntimeUiFactory.NavyElevated, RuntimeUiFactory.InkLight, 16);
                _choices[i].onClick.AddListener(() => Select(index));
                _choices[i].gameObject.SetActive(false);
            }
            _previous.onClick.AddListener(() => ChangePage(-1));
            _next.onClick.AddListener(() => ChangePage(1));
            _back.onClick.AddListener(() => close());
            _card.gameObject.SetActive(false);
        }

        public void Open()
        {
            _page = 0;
            _card.gameObject.SetActive(true);
            Resize();
            Refresh();
            EventSystem.current?.SetSelectedGameObject(_next.gameObject);
        }

        public void Hide() => _card.gameObject.SetActive(false);

        public void Resize()
        {
            if (_width == Screen.width && _height == Screen.height) return;
            _width = Screen.width;
            _height = Screen.height;
            var portrait = _height > _width;
            _card.anchorMin = portrait ? new Vector2(0.035f, 0.12f) : new Vector2(0.23f, 0.12f);
            _card.anchorMax = portrait ? new Vector2(0.965f, 0.88f) : new Vector2(0.77f, 0.88f);
            _card.offsetMin = _card.offsetMax = Vector2.zero;
            if (IsOpen) RuntimeUiFactory.ConfigureDirectionalNavigation(_card);
        }

        private void ChangePage(int direction)
        {
            _page = (_page + direction + 10) % 10;
            Refresh();
        }

        private void Select(int index)
        {
            if (PageEntries == null || index < 0 || index >= PageEntries.Length
                || !ArrivalJournalTracker.CanTrack(PageEntries[index].Id)) return;
            _selected = index;
            RefreshChoices(false);
        }

        private void RefreshChoices(bool reset)
        {
            var entries = PageEntries;
            if (reset) _selected = -1;
            _body.gameObject.SetActive(entries == null);
            for (int i = 0; i < _choices.Length; i++)
            {
                bool visible = entries != null && i < entries.Length;
                _choices[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var entry = entries[i];
                bool done = ArrivalJournalTracker.Complete(entry.Id);
                bool available = ArrivalJournalTracker.CanTrack(entry.Id);
                _choices[i].interactable = available;
                if (_selected < 0 && available) _selected = i;
                _choices[i].GetComponentInChildren<UnityEngine.UI.Text>().text =
                    (done ? "[Done] " : !available ? "[Unavailable] " : _selected == i ? "[Selected] " : "")
                    + entry.Name + " · " + entry.Hint;
            }
            _track.interactable = _selected >= 0;
            RuntimeUiFactory.ConfigureDirectionalNavigation(_card);
        }

        private void Refresh()
        {
            var canTrack = PageEntries != null;
            _track.gameObject.SetActive(canTrack);
            _back.GetComponent<RectTransform>().anchorMin = canTrack
                ? new Vector2(0.52f, 0.03f) : new Vector2(0.24f, 0.03f);
            _back.GetComponent<RectTransform>().anchorMax = canTrack
                ? new Vector2(0.94f, 0.12f) : new Vector2(0.76f, 0.12f);
            var session = Object.FindAnyObjectByType<LevelSession>();
            var quests = Object.FindAnyObjectByType<WorldQuestDirector>();
            var wonders = Object.FindAnyObjectByType<SecretWonderRegistry>();
            bool Built(string id) => session != null && session.HasInvention(id);
            bool Claimed(string id) => wonders != null && wonders.HasClaimed(id);
            string Mark(bool done, string text) => (done ? "[Done] " : "[  ] ") + text;
            if (_page == 0)
            {
                _heading.text = "1 / 10  ·  MAIN ROUTE";
                var coach = Object.FindAnyObjectByType<ArrivalObjectiveCoach>();
                _body.text = (coach != null ? coach.GoalCopyForDiagnostics : "Explore Rainbow Kingdom.") + "\n\n"
                    + Mark(Built("boing_o_matic"), "Collect the three parts and build at the Workshop.") + "\n\n"
                    + Mark(quests != null && quests.HasReachedCheckpoint("Checkpoint_GulchFar"),
                        "Follow the lantern trail across Gulch.") + "\n\n"
                    + Mark(Claimed("arrival_signal_pinwheel") || Claimed("arrival_signal_bridge"),
                        "Power Castle: repair either the meadow Pinwheel signal or the creek Ribbon Bridge signal. Walk through the open center gate.") + "\n\n"
                    + Mark(PlayerProgressSave.HasCompletedWorld("RainbowWorld_Arrival"),
                        "Strike Rattle's relay, free the King and open the nine roads.");
            }
            else if (_page == 1)
            {
                _heading.text = "2 / 10  ·  FIELD CRAFTS";
                var yard = Object.FindAnyObjectByType<GulchSalvageEncounter>();
                var yardStep = yard == null ? "Gulch Salvage Yard: repair a field signal, then approach the west yard."
                    : yard.Stage == 0 ? (yard.HasFieldPower ? "Gulch Salvage Yard: approach the west yard to engage the craft patrol."
                        : "Gulch Salvage Yard: repair either field signal to power the yard.")
                    : yard.Stage == 1 ? "Gulch Salvage Yard: defeat the craft patrol to recover the salvage."
                    : "Gulch Salvage Yard cleared.";
                _body.text = Mark(Built("craft_pinwheel_boost"), "Paper Pinwheel: bring Rainbow Goo to the meadow station.") + "\n\n"
                    + Mark(Built("craft_ribbon_bridge"), "Ribbon Bridge: build at the creek station to unfold the crossing.") + "\n\n"
                    + Mark(Claimed(RainbowTrailCircuit.RewardId), "Trail circuit: launch from the pinwheel, land on the overlook and cross the bridge.") + "\n\n"
                    + Mark(Claimed(GulchSalvageEncounter.RewardId), yardStep);
            }
            else if (_page == 2)
            {
                _heading.text = "3 / 10  ·  DISCOVERIES";
                _body.text = Mark(Claimed("arrival_meadow_windwheel"), "Meadow Windwheel: explore the meadow.") + "\n\n"
                    + Mark(Claimed("arrival_meadow_overlook"), "Paperwind Overlook: reach the deck or walk its ramp.") + "\n\n"
                    + Mark(Claimed(CreekSurveyStation.RewardId), "Creek Survey: use the compass on the creek lookout.") + "\n\n"
                    + Mark(Claimed(RainbowWaterGarden.WonderId), "Water Garden: spray the three blooms in order.") + "\n\n"
                    + Mark(Claimed(CreekWindChart.RewardId), "Creek Wind Chart: power the vane with the Paper Pinwheel.");
            }
            else if (_page == 3)
            {
                _heading.text = "4 / 10  ·  TRAIL REPAIRS";
                var mosaic = Object.FindAnyObjectByType<CastleMosaicPuzzle>();
                var mosaicStep = mosaic == null ? "At Castle, clean the mosaic with water, fit a field craft, then ground-pound it."
                    : mosaic.Stage == 0 ? "Castle Mosaic: spray the dirty panel with water."
                    : mosaic.Stage == 1 ? "Castle Mosaic: interact with either field craft at the clean panel."
                    : mosaic.Stage == 2 ? "Castle Mosaic: ground-pound the restored panel."
                    : "Castle Mosaic restored.";
                _body.text = Mark(Claimed(MeadowFoldTrail.RewardId), "Meadow Fold Trail: fold the three numbered signs in order.") + "\n\n"
                    + Mark(Claimed("arrival_signal_vesper"), "Vesper signals: repair the meadow, creek and Castle posts.") + "\n\n"
                    + Mark(Claimed(MeadowKiteExcursion.RewardId), "Meadow Kite: fold, spin and weave at the three ridge workbenches.") + "\n\n"
                    + Mark(Claimed("arrival_castle_press_3"), "Castle banners: with Boing built, ground-pound the three numbered presses.") + "\n\n"
                    + Mark(Claimed(CastleMosaicPuzzle.RewardId), mosaicStep);
            }
            else if (_page == 4)
            {
                _heading.text = "5 / 10  ·  FIRST-CLEAR SPLITS";
                _body.text = LocalPlayClock.RainbowRouteSummary + "\n\n" + LocalPlayClock.PauseSummary
                    + "\n\nActive time at each milestone. Unrecorded milestones show --:--.";
            }
            else if (_page == 5 || _page == 6)
            {
                _heading.text = _page == 5 ? "6 / 10  ·  REGIONAL EXPERIMENTS" : "7 / 10  ·  FIELD EXPEDITIONS";
                _body.text = _page == 5
                    ? Mark(Claimed(RainbowTurbineSurvey.RewardId), "Turbine Survey: spray inlets or land with a crafted launch.") + "\n\n"
                    + Mark(Claimed(RainbowPressureLab.RewardId), "Pressure Routing Lab: select valves and spray the inlet.") + "\n\n"
                    + Mark(Claimed(RainbowBalanceGarden.RewardId), "Balance Garden: weigh the lever with water and land on the pad.") + "\n\n"
                    + Mark(Claimed(RainbowPrismSurveyDial.RewardId), "Prism Survey Dial: light the dial with a placed beacon.")
                    : Mark(Claimed(RainbowFieldSupplyExpedition.RewardId), "Field Supply: assemble a kit and deliver to three depots.") + "\n\n"
                    + Mark(Claimed(RainbowMagnetGarden.RewardId), "Magnet Garden: pull iron into its sockets.") + "\n\n"
                    + Mark(Claimed(RainbowSignalRelay.RewardId), "Signal Meadow: power the relay with a craft.") + "\n\n"
                    + Mark(Claimed(RainbowPulleyYard.RewardId), "Pulley Yard: select 2:1 and spray the wheel to lift the parcel.");
            }
            else if (_page == 7)
            {
                _heading.text = "8 / 10  ·  FIELD DISCOVERIES";
                _body.text = Mark(Claimed(RainbowLostCourier.RewardId), "Lost Courier: repair and escort the courier to its depot.") + "\n\n"
                    + Mark(Claimed(RainbowSummitWindSurvey.RewardId), "Summit Wind Survey: use a Lift or cross a Span near each vane.") + "\n\n"
                    + Mark(Claimed(RainbowSailLab.RewardId), "Sail Cart Lab: compare three sail angles and aim for the target.") + "\n\n"
                    + Mark(Claimed(RainbowCounterweightCrossing.RewardId), "Counterweight Crossing: load and balance the bridge.");
            }
            else
            {
                _heading.text = _page == 8 ? "9 / 10  ·  CRAFT DISCOVERIES" : "10 / 10  ·  CRAFT DISCOVERIES";
                var workshop = Object.FindAnyObjectByType<RainbowMaterialWorkshop>();
                _body.text = "";
                if (workshop == null) _body.text = "Visit the Rainbow field workshop to discover recipes.";
                else
                {
                    int start = (_page - 8) * 4;
                    for (int i = start; i < Mathf.Min(start + 4, workshop.RecipeCount); i++)
                    {
                        var recipe = workshop.Recipe(i);
                        var parts = recipe.RequiredMaterials;
                        string pair = parts != null ? string.Join(" + ", System.Linq.Enumerable.Select(parts,
                            id => CollectibleNaming.PrettyId(id))) : "";
                        _body.text += Mark(recipe.Built, recipe.Title + " · " + pair) + "\n\n";
                    }
                }
            }
            RefreshChoices(true);
        }

        private static void Anchors(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
