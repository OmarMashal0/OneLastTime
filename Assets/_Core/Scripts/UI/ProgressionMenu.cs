using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using OneLastTime.Interaction;
using OneLastTime.Player;

namespace OneLastTime.UI
{
    [DefaultExecutionOrder(-150)]
    public sealed class ProgressionMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static int CloseFrame { get; private set; } = -1;
        private static ProgressionMenu owner;
        [SerializeField] private Sprite traderArt;
        [SerializeField] private Sprite tradePanelArt;
        [SerializeField] private Sprite skillsBackground;
        [SerializeField] private Sprite coinArt;
        [SerializeField] private Sprite[] skillEmblems;
        [SerializeField] private Sprite skillRowArt;
        [SerializeField] private Sprite skillPointIcon;
        public Sprite SkillPointIcon => skillPointIcon;
        private static readonly string[] Names = { "Movement Speed", "Sword Damage", "Attack Speed", "Max Health", "Armor", "Double Jump" };
        private static readonly string[] Descriptions = {
            "Move 12% faster per rank (up to +36%).", "Each rank adds +2, +4, then +5 damage.", "Attack speed bonuses: 8%, 20%, then 35%.",
            "Gain 20 maximum health per upgrade.", "Damage reduction: 12%, 30%, then 50%.", "Unlock one extra jump in the air." };
        private static readonly string[] ShortNames = { "Speed", "Damage", "Attack Speed", "Max Health", "Armor", "Double Jump" };
        private static readonly Color Gold = new Color32(232, 190, 110, 255);
        private static readonly Color Ink = new Color32(57, 36, 30, 255);
        private static readonly Color Red = new Color32(145, 45, 33, 255);
        private PlayerMovement movement;
        private PlayerAttack attack;
        private Trader trader;
        private GameObject canvasRoot, overlay;
        private RectTransform skillsPage, tradePage, activePage;
        private CanvasGroup group;
        private TextMeshProUGUI levelText, xpText, pointsText, coinsText, tradePoints, tradeCoins, status, tradeStatus, hint;
        private Image xpFill;
        private readonly Button[,] nodes = new Button[6, 3];
        private readonly Image[,] nodePanels = new Image[6, 3], links = new Image[6, 3];
        private readonly Outline[,] nodeEdges = new Outline[6, 3];
        private readonly TextMeshProUGUI[,] nodeLabels = new TextMeshProUGUI[6, 3];
        private readonly TextMeshProUGUI[] branchRanks = new TextMeshProUGUI[6];
        private TextMeshProUGUI detailTitle, detailRank, detailDescription, detailValue, detailCost;
        private Image detailIcon;
        private Button learnButton, resetButton;
        private RectTransform pointsHelp;
        private int selectedSkill, selectedTier;
        private float resetUntil, upgradeGlow;
        private Sprite medicineArt;
        private readonly RectTransform[] tradeRewards = new RectTransform[2];
        private readonly Button[] convertButtons = new Button[2];
        private readonly TextMeshProUGUI[] tradeCosts = new TextMeshProUGUI[2], tradeOwned = new TextMeshProUGUI[2], tradeAfter = new TextMeshProUGUI[2];
        private int lastTrade = -1;
        private Button skillsClose, tradeClose;
        private TMP_FontAsset bodyFont;
        private float savedScale, opening, tradePulse, flashUntil;
        private string flash;
        private bool oldCursor;
        private CursorLockMode oldLock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMenuState() { IsOpen = false; owner = null; CloseFrame = -1; }
        private void Start()
        {
            movement = GetComponent<PlayerMovement>();
            attack = GetComponent<PlayerAttack>();
            Build();
            PlayerProgression.Changed += Refresh;
            PlayerProgression.LeveledUp += OnLevelUp;
            Refresh();
        }
        public bool CanOpen => movement != null && movement.isActiveAndEnabled && movement.canMove && !movement.CombatActionLocked &&
            !movement.IsDashing && !movement.IsClimbing && !movement.IsParrying && !movement.IsHealing &&
            (attack == null || !attack.IsAttacking) && !GameInput.Blocked && !GameMenu.OverlayOpen && Time.timeScale > 0f;
        private void Update()
        {
            bool toggle = Input.GetKeyDown(GameInput.Get(GameInput.Action.Skills));
            if (IsOpen && owner == this)
            {
                if (toggle || Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
                opening = Mathf.Min(1f, opening + Time.unscaledDeltaTime / 0.14f);
                group.alpha = opening;
                activePage.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, Mathf.SmoothStep(0, 1, opening));
                tradePulse = Mathf.MoveTowards(tradePulse, 0, Time.unscaledDeltaTime * 3f);
                for (int i = 0; i < tradeRewards.Length; i++)
                    tradeRewards[i].localScale = Vector3.one * (1f + (lastTrade == i ? tradePulse * 0.12f : 0f));
                if (trader == null) AnimateSkillSelection();
                bool showingMessage = flash != null && Time.unscaledTime < flashUntil;
                status.text = showingMessage ? flash : PlayerProgression.Points > 0
                    ? "Choose an upgrade to spend your skill points."
                    : "No skill points yet. Level up or trade coins with the broker.";
                tradeStatus.text = showingMessage ? flash : "";
                if (resetUntil > 0 && Time.unscaledTime >= resetUntil)
                {
                    resetUntil = 0;
                    resetButton.GetComponentInChildren<TextMeshProUGUI>().text = "Reset skills";
                }
                if (trader != null && !trader.IsNear(transform.position)) Close();
            }
            else if (toggle && CanOpen) Open(null);
        }
        public void Open(Trader merchant)
        {
            if (!CanOpen || overlay == null || (merchant != null && !merchant.IsNear(transform.position))) return;
            trader = merchant;
            lastTrade = -1;
            tradePulse = 0;
            resetUntil = 0;
            pointsHelp.gameObject.SetActive(false);
            owner = this;
            IsOpen = true;
            savedScale = Effects.ActionFeedback.UnpausedTimeScale;
            oldCursor = Cursor.visible;
            oldLock = Cursor.lockState;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            GameInput.Blocked = true;
            Time.timeScale = 0f;
            skillsPage.gameObject.SetActive(merchant == null);
            tradePage.gameObject.SetActive(merchant != null);
            activePage = merchant != null ? tradePage : skillsPage;
            group = activePage.GetComponent<CanvasGroup>();
            opening = 0;
            group.alpha = 0;
            flash = null;
            canvasRoot.transform.SetAsLastSibling();
            overlay.SetActive(true);
            Refresh();
            MenuSfx.QuietThisFrame();
            Select(merchant != null ? FirstTrade() : FirstUpgrade());
        }
        public void Close()
        {
            if (owner != this) return;
            if (pointsHelp != null) pointsHelp.gameObject.SetActive(false);
            if (overlay != null) overlay.SetActive(false);
            IsOpen = false;
            owner = null;
            CloseFrame = Time.frameCount;
            GameInput.Blocked = false;
            if (Time.timeScale == 0f) Time.timeScale = Effects.ActionFeedback.ResumeTimeScale(savedScale);
            Cursor.visible = oldCursor;
            Cursor.lockState = oldLock;
            trader = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        private static void Select(Selectable value)
        {
            if (value != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(value.gameObject);
        }
        private Button FirstUpgrade() => nodes[selectedSkill, selectedTier];

        private void ChooseNode(int skill, int tier)
        {
            upgradeGlow = 0;
            selectedSkill = skill;
            selectedTier = tier;
            RefreshTree();
        }

        private void BuySelected()
        {
            if (!IsOpen || trader != null || selectedTier != PlayerProgression.Rank((PlayerProgression.Skill)selectedSkill)) return;
            if (!PlayerProgression.Buy((PlayerProgression.Skill)selectedSkill)) return;
            upgradeGlow = 1f;
            Flash(Names[selectedSkill] + " learned.");
            MenuSfx.Confirm();
            Refresh();
            Select(nodes[selectedSkill, selectedTier]);
        }

        private void ResetUpgrades()
        {
            if (!IsOpen || trader != null || PlayerProgression.SpentSkillPoints == 0) return;
            if (resetUntil <= Time.unscaledTime)
            {
                resetUntil = Time.unscaledTime + 4f;
                resetButton.GetComponentInChildren<TextMeshProUGUI>().text = "Confirm reset";
                Flash("Refund all " + PlayerProgression.SpentSkillPoints + " spent skill points? Press Reset again to confirm.");
                return;
            }
            resetUntil = 0;
            int refund = PlayerProgression.ResetSkills();
            Flash(refund + " skill points refunded.");
            MenuSfx.Confirm();
            Refresh();
            Select(FirstUpgrade());
        }

        private Button FirstTrade()
        {
            foreach (var button in convertButtons) if (button.interactable) return button;
            return tradeClose;
        }

        private void Trade(bool medicine)
        {
            if (!IsOpen || trader == null || !tradePage.gameObject.activeSelf || !trader.IsNear(transform.position)) return;
            int price = medicine ? trader.MedicinePrice : trader.CoinPrice;
            bool bought = medicine ? PlayerProgression.BuyMedicine(price) : PlayerProgression.Exchange(price);
            if (!bought) { Flash("You need " + price + " coins."); return; }
            lastTrade = medicine ? 1 : 0;
            tradePulse = 1f;
            trader.PlayDeal();
            Flash(medicine ? "Healing gourd added. Use " + GameInput.Get(GameInput.Action.Heal) + " to restore 50% health."
                : "Skill point received. Open Skills to choose an upgrade.");
            Systems.AudioManager.Play(Systems.Sfx.KeyPickup, 0.6f);
            Select(convertButtons[lastTrade].interactable ? convertButtons[lastTrade] : FirstTrade());
        }

        private void Flash(string value) { flash = value; flashUntil = Time.unscaledTime + 2f; }

        private static Color SkillAccent(int index)
        {
            if (index == 0 || index == 5) return new Color32(67, 112, 96, 255);
            return index == 1 || index == 2 ? Red : new Color32(143, 105, 45, 255);
        }

        private static string SkillValue(int index, int rank)
        {
            int bonus = PlayerProgression.SkillBonus((PlayerProgression.Skill)index, rank);
            switch (index)
            {
                case 0: return "+" + bonus + "%";
                case 1: return "+" + bonus + " damage";
                case 2: return "+" + bonus + "%";
                case 3: return "+" + bonus + " HP";
                case 4: return bonus + "% less";
                default: return rank > 0 ? "2 jumps" : "1 jump";
            }
        }

        private void RefreshTree()
        {
            Color paper = new Color32(76, 66, 57, 255);
            for (int i = 0; i < 6; i++)
            {
                int rank = PlayerProgression.Rank((PlayerProgression.Skill)i);
                branchRanks[i].text = rank + " / " + PlayerProgression.MaxRank((PlayerProgression.Skill)i);
                for (int tier = 0; tier < PlayerProgression.MaxRank((PlayerProgression.Skill)i); tier++)
                {
                    bool learned = tier < rank, next = tier == rank;
                    int cost = i == 5 ? 2 : tier + 1;
                    bool affordable = next && PlayerProgression.Points >= cost;
                    nodePanels[i, tier].color = learned ? Color.Lerp(SkillAccent(i), new Color32(43, 37, 34, 255), 0.4f) : next ? paper : new Color32(30, 28, 26, 255);
                    var icon = nodes[i, tier].transform.Find("Icon");
                    Color foreground = learned || next ? Color.Lerp(new Color32(211, 194, 159, 255), SkillAccent(i), 0.30f) : new Color32(88, 83, 75, 255);
                    if (icon != null) icon.GetComponent<Image>().color = foreground;
                    nodes[i, tier].GetComponentInChildren<TextMeshProUGUI>().color = foreground;
                    nodeLabels[i, tier].text = learned ? "Learned" : next ? cost + (cost == 1 ? " point" : " points") : "Locked";
                    nodeLabels[i, tier].color = learned || affordable ? new Color32(195, 172, 131, 255) : next ? new Color32(185, 171, 151, 255) : new Color32(109, 102, 91, 255);
                    bool chosen = selectedSkill == i && selectedTier == tier;
                    nodeEdges[i, tier].effectColor = chosen ? Color.Lerp(SkillAccent(i), new Color32(211, 194, 159, 255), 0.35f) : new Color(0, 0, 0, 0.35f);
                    nodeEdges[i, tier].effectDistance = chosen ? new Vector2(3, -3) : new Vector2(1, -1);
                    if (tier > 0) links[i, tier].color = tier <= rank ? SkillAccent(i) : new Color32(111, 92, 76, 255);
                }
            }
            int current = PlayerProgression.Rank((PlayerProgression.Skill)selectedSkill);
            int price = selectedSkill == 5 ? 2 : selectedTier + 1;
            bool owned = selectedTier < current, ready = selectedTier == current;
            detailTitle.text = Names[selectedSkill] + (selectedSkill == 5 ? "" : "  " + new[] { "I", "II", "III" }[selectedTier]);
            detailRank.text = owned ? "Learned" : ready ? "Next rank available" : "Learn rank " + selectedTier + " first";
            detailRank.color = Color.Lerp(SkillAccent(selectedSkill), new Color32(211, 194, 159, 255), 0.40f);
            detailDescription.text = Descriptions[selectedSkill];
            detailValue.text = "Current: " + SkillValue(selectedSkill, current) + "     >     This rank: " + SkillValue(selectedSkill, selectedTier + 1);
            detailIcon.sprite = skillEmblems != null && selectedSkill < skillEmblems.Length ? skillEmblems[selectedSkill] : null;
            detailIcon.color = Color.Lerp(SkillAccent(selectedSkill), new Color32(211, 194, 159, 255), 0.35f);
            detailCost.text = owned ? "Already learned" : "Cost: " + price + (price == 1 ? " skill point" : " skill points");
            learnButton.interactable = ready && PlayerProgression.Points >= price;
            learnButton.GetComponentInChildren<TextMeshProUGUI>().text = owned ? "Learned" : !ready ? "Previous rank required" : PlayerProgression.Points < price ? "Not enough points" : selectedSkill == 5 ? "Unlock" : "Learn rank";
            resetButton.interactable = PlayerProgression.SpentSkillPoints > 0;
            resetButton.GetComponentInChildren<TextMeshProUGUI>().text = resetUntil > Time.unscaledTime ? "Confirm reset" : "Reset skills";
        }

        private void AnimateSkillSelection()
        {
            upgradeGlow = Mathf.MoveTowards(upgradeGlow, 0f, Time.unscaledDeltaTime * 1.4f);
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
            Color accent = Color.Lerp(SkillAccent(selectedSkill), new Color32(211, 194, 159, 255), 0.35f);
            nodeEdges[selectedSkill, selectedTier].effectColor = Color.Lerp(accent * 0.80f, accent, breath);
            nodeEdges[selectedSkill, selectedTier].effectDistance = Vector2.one * (2f + breath + upgradeGlow * 3f);
            if (upgradeGlow > 0f)
                nodeEdges[selectedSkill, selectedTier].effectColor = Color.Lerp(accent, new Color32(230, 203, 139, 255), upgradeGlow);
        }

        private void OnLevelUp()
        {
            Effects.ActionFeedback.Popup(transform.position + Vector3.up * 1.2f,
                "LEVEL " + PlayerProgression.Level + "   +1 SKILL POINT", new Color(1f, 0.88f, 0.45f));
            Effects.ActionFeedback.Burst(transform.position + Vector3.up * 0.6f, new Color(1f, 0.83f, 0.4f), 14);
            Systems.AudioManager.Play(Systems.Sfx.Checkpoint, 0.6f);
        }
        private void Refresh()
        {
            if (levelText == null) return;
            levelText.text = "Level " + PlayerProgression.Level;
            xpText.text = PlayerProgression.XP + " / " + PlayerProgression.XPNeeded + " XP";
            xpFill.fillAmount = (float)PlayerProgression.XP / PlayerProgression.XPNeeded;
            pointsText.text = PlayerProgression.Points.ToString();
            coinsText.text = PlayerProgression.Coins.ToString("N0");
            tradePoints.text = PlayerProgression.Points.ToString("N0");
            tradeCoins.text = PlayerProgression.Coins.ToString("N0");
            hint.text = "Click a rank, then Learn        " + GameInput.Get(GameInput.Action.Skills) + " / Esc  Close";
            RefreshTree();
            if (trader != null)
            {
                for (int i = 0; i < convertButtons.Length; i++)
                {
                    int price = i == 1 ? trader.MedicinePrice : trader.CoinPrice;
                    int remaining = PlayerProgression.Coins - price;
                    tradeCosts[i].text = price + (price == 1 ? " coin" : " coins");
                    tradeOwned[i].text = "Owned: " + (i == 1 ? PlayerHealing.Count : PlayerProgression.Points);
                    tradeAfter[i].text = remaining >= 0 ? "After: " + remaining + " coins" : "Need " + -remaining + " more";
                    tradeAfter[i].color = remaining >= 0 ? new Color32(76, 101, 80, 255) : Red;
                    convertButtons[i].interactable = remaining >= 0;
                    convertButtons[i].GetComponentInChildren<TextMeshProUGUI>().text = remaining >= 0 ? "Convert coins" : "Not enough coins";
                }
            }
        }

        private TextMeshProUGUI Label(Transform parent, string name, string value, float size, float x, float y, float width, float height,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var text = MenuKit.NewText(parent, name, value, size, Ink, align);
            if (bodyFont != null) text.font = bodyFont;
            text.fontStyle = FontStyles.Normal;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Overflow;
            Place(text.rectTransform, x, y, width, height);
            return text;
        }
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
        private Image Picture(Transform parent, string name, Sprite sprite, float x, float y, float width, float height)
        {
            var image = MenuKit.NewImage(parent, name, sprite, Color.white);
            image.preserveAspect = true;
            Place(image.rectTransform, x, y, width, height);
            image.rectTransform.pivot = Vector2.one * 0.5f;
            image.rectTransform.anchoredPosition = new Vector2(x + width * 0.5f, -y - height * 0.5f);
            return image;
        }
        private Button MakeButton(Transform parent, string value, float x, float y, float width, float height, UnityEngine.Events.UnityAction action, bool simple = false)
        {
            var image = MenuKit.NewImage(parent, value, simple ? null : skillRowArt, Color.white, true);
            image.type = simple ? Image.Type.Simple : Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 4f;
            Place(image.rectTransform, x, y, width, height);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = simple ? Red : Color.white;
            colors.highlightedColor = simple ? new Color32(175, 61, 45, 255) : new Color(1f, 0.86f, 0.57f);
            colors.pressedColor = simple ? new Color32(107, 34, 26, 255) : new Color(0.8f, 0.64f, 0.4f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = simple ? new Color32(153, 140, 122, 255) : new Color(0.7f, 0.7f, 0.7f, 1f);
            button.colors = colors;
            button.onClick.AddListener(action);
            var label = Label(image.transform, "Label", value, 20, 8, 0, width - 16, height);
            label.color = simple ? new Color32(255, 246, 223, 255) : Red;
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
            label.fontSizeMax = 24;
            label.enableWordWrapping = false;
            return button;
        }
        private RectTransform Page(string name, float width, float height)
        {
            var rect = MenuKit.NewRect(name, overlay.transform);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.sizeDelta = new Vector2(width, height);
            rect.gameObject.AddComponent<CanvasGroup>();
            var paper = rect.gameObject.AddComponent<Image>();
            paper.sprite = MenuKit.Scroll;
            paper.type = Image.Type.Sliced;
            paper.pixelsPerUnitMultiplier = 0.25f;
            return rect;
        }
        private void Build()
        {
            bodyFont = Resources.Load<TMP_FontAsset>("Fonts/Bitter Medium SDF");   // readable serif
            if (bodyFont == null) bodyFont = MenuKit.Font;
            var healing = GetComponent<PlayerHealing>();
            medicineArt = healing != null ? healing.Icon : null;
            canvasRoot = MenuKit.NewScreenUI(gameObject.scene, "ProgressionUI", 900, interactive: true);
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var dim = MenuKit.NewImage(canvasRoot.transform, "Dim", null, new Color(0.02f, 0.01f, 0.03f, 0.78f), true);
            MenuKit.Stretch(dim.rectTransform);
            overlay = dim.gameObject;
            BuildSkills();
            BuildExchange();
            overlay.SetActive(false);
        }
        private void BuildSkills()
        {
            skillsPage = Page("SkillTree", 1440, 980);
            var page = skillsPage.GetComponent<Image>();
            page.sprite = WoodBoard();   // plain dark planks: calm behind the tree
            page.type = Image.Type.Simple;
            page.color = Color.white;
            var frame = MenuKit.NewImage(skillsPage, "Frame", PlayerHUD.RoundedOutline(), new Color32(201, 160, 92, 200));
            frame.type = Image.Type.Sliced;
            MenuKit.Stretch(frame.rectTransform);
            Label(skillsPage, "Title", "Skills", 44, 48, 26, 350, 56, TextAlignmentOptions.MidlineLeft).color = Gold;

            // wallet: coins and skill points each in their own chip, the ? sits right after the points
            Chip(skillsPage, 856, 30, 170);
            Picture(skillsPage, "CoinsIcon", coinArt, 870, 39, 32, 32);
            coinsText = Label(skillsPage, "Coins", "", 26, 912, 34, 104, 42, TextAlignmentOptions.MidlineLeft);
            Chip(skillsPage, 1040, 30, 170);
            Picture(skillsPage, "PointsIcon", skillPointIcon, 1050, 35, 44, 40);
            pointsText = Label(skillsPage, "Points", "", 26, 1100, 34, 64, 42, TextAlignmentOptions.MidlineLeft);
            var help = MakeButton(skillsPage, "?", 1166, 39, 34, 34, () => pointsHelp.gameObject.SetActive(!pointsHelp.gameObject.activeSelf), true);
            skillsClose = MakeButton(skillsPage, "X", 1348, 30, 48, 48, Close, true);
            levelText = Label(skillsPage, "Level", "", 26, 64, 106, 140, 32, TextAlignmentOptions.MidlineLeft);
            var track = MenuKit.NewImage(skillsPage, "XP Track", null, new Color32(163, 145, 116, 255));
            Place(track.rectTransform, 224, 117, 470, 12);
            xpFill = MenuKit.NewImage(track.transform, "XP Fill", null, new Color32(121, 139, 115, 255));
            xpFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f);
            xpFill.type = Image.Type.Filled;
            xpFill.fillMethod = Image.FillMethod.Horizontal;
            MenuKit.Stretch(xpFill.rectTransform);
            xpText = Label(skillsPage, "XP", "", 22, 718, 108, 300, 30, TextAlignmentOptions.MidlineLeft);
            resetButton = MakeButton(skillsPage, "Reset skills", 1152, 104, 224, 40, ResetUpgrades, true);
            var board = MenuKit.NewImage(skillsPage, "TreeBoard", PlayerHUD.Rounded(), new Color32(20, 14, 10, 120));
            board.type = Image.Type.Sliced;
            Place(board.rectTransform, 48, 172, 1344, 478);
            string[] disciplines = { "Mobility", "Swordplay", "Vitality" };
            int[] order = { 0, 5, 1, 2, 3, 4 };
            for (int column = 0; column < 3; column++)
            {
                Color accent = Color.Lerp(SkillAccent(order[column * 2]), new Color32(211, 194, 159, 255), 0.30f);
                Label(skillsPage, "Discipline", disciplines[column], 26, 48 + column * 456, 184, 432, 36).color = accent;
                var rule = MenuKit.NewImage(skillsPage, "DisciplineAccent", null, new Color(accent.r, accent.g, accent.b, 0.45f));
                Place(rule.rectTransform, 116 + column * 456, 219, 296, 2);
                for (int branch = 0; branch < 2; branch++) BuildBranch(order[column * 2 + branch], 48 + column * 456 + (branch == 0 ? 112 : 320));
            }
            var detail = MenuKit.NewImage(skillsPage, "SelectedSkill", PlayerHUD.Rounded(), new Color32(20, 14, 10, 170));
            detail.type = Image.Type.Sliced;
            Place(detail.rectTransform, 48, 670, 1344, 200);
            detailIcon = Picture(skillsPage, "SelectedIcon", null, 76, 722, 92, 92);
            detailTitle = Label(skillsPage, "SelectedTitle", "", 32, 196, 686, 800, 44, TextAlignmentOptions.MidlineLeft);
            detailRank = Label(skillsPage, "SelectedRank", "", 20, 196, 730, 800, 28, TextAlignmentOptions.MidlineLeft);
            detailDescription = Label(skillsPage, "Description", "", 23, 196, 766, 800, 34, TextAlignmentOptions.MidlineLeft);
            detailValue = Label(skillsPage, "StatPreview", "", 22, 196, 812, 800, 32, TextAlignmentOptions.MidlineLeft);
            detailCost = Label(skillsPage, "Cost", "", 22, 1060, 700, 312, 32);
            learnButton = MakeButton(skillsPage, "Learn rank", 1080, 752, 280, 58, BuySelected, true);
            status = Label(skillsPage, "Status", "", 22, 48, 886, 1344, 34);
            hint = Label(skillsPage, "Controls", "", 19, 48, 930, 1344, 28);
            pointsHelp = MenuKit.NewRect("SkillPointsHelp", skillsPage);
            Place(pointsHelp, 760, 84, 444, 206);
            var helpBack = pointsHelp.gameObject.AddComponent<Image>();
            helpBack.sprite = PlayerHUD.Rounded(); helpBack.type = Image.Type.Sliced; helpBack.color = new Color32(28, 20, 15, 245);
            Label(pointsHelp, "HelpTitle", "How to earn skill points", 23, 20, 12, 404, 34, TextAlignmentOptions.MidlineLeft).color = new Color32(195, 172, 131, 255);
            Label(pointsHelp, "HelpText", "Level up: +1 skill point.\nEarn XP from enemies and story milestones.\nTrade coins with the broker for more points.\nReset refunds points spent on upgrades.", 20, 20, 54, 404, 140, TextAlignmentOptions.TopLeft).color = new Color32(247, 234, 211, 255);
            var events = help.gameObject.AddComponent<EventTrigger>();
            foreach (var type in new[] { EventTriggerType.PointerEnter, EventTriggerType.Select, EventTriggerType.PointerExit, EventTriggerType.Deselect })
            {
                bool show = type == EventTriggerType.PointerEnter || type == EventTriggerType.Select;
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => pointsHelp.gameObject.SetActive(show));
                events.triggers.Add(entry);
            }
            foreach (var text in skillsPage.GetComponentsInChildren<TextMeshProUGUI>(true))
                if (text.color == Ink) text.color = new Color32(218, 205, 182, 255);
            StyleSkillButton(learnButton, "ActionButton", false);
            StyleSkillButton(resetButton, "ActionButton", false);
            StyleSkillButton(skillsClose, "CloseButton", true);
            StyleSkillButton(help, "HelpButton", true);
            pointsHelp.gameObject.SetActive(false);
        }

        private void Chip(Transform parent, float x, float y, float width)
        {
            var chip = MenuKit.NewImage(parent, "Chip", PlayerHUD.Rounded(), new Color32(20, 14, 10, 170));
            chip.type = Image.Type.Sliced;
            Place(chip.rectTransform, x, y, width, 52);
            var edge = MenuKit.NewImage(chip.transform, "Edge", PlayerHUD.RoundedOutline(), new Color32(201, 160, 92, 120));
            edge.type = Image.Type.Sliced;
            MenuKit.Stretch(edge.rectTransform);
        }

        // dark horizontal planks drawn once: grain from Perlin noise, a seam every plank
        private static Sprite woodBoard;
        private static Sprite WoodBoard()
        {
            if (woodBoard != null) return woodBoard;
            const int w = 288, h = 196, plank = 28;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int row = y / plank;
                float tone = 0.9f + 0.1f * Mathf.PerlinNoise(row * 3.1f, 0.5f);
                for (int x = 0; x < w; x++)
                {
                    float grain = Mathf.PerlinNoise(x * 0.04f + row * 7f, y * 0.6f);
                    float k = tone * (0.82f + 0.18f * grain);
                    bool seam = y % plank == 0;
                    if (seam) k *= 0.7f;
                    else if (y % plank == 1) k *= 1.12f;   // soft highlight under each seam
                    px[y * w + x] = new Color(0.30f * k, 0.20f * k, 0.13f * k, 1f);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            woodBoard = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * 0.5f, 100f);
            return woodBoard;
        }

        private void StyleSkillButton(Button button, string asset, bool bakedSymbol)
        {
            var image = button.GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>("UI/Skills/" + asset);
            image.type = Image.Type.Simple;
            image.preserveAspect = bakedSymbol;
            image.color = Color.white;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.10f, 1.05f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.70f, 0.72f, 0.67f);
            colors.disabledColor = new Color(0.55f, 0.53f, 0.49f, 0.8f);
            button.colors = colors;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.color = new Color32(225, 213, 190, 255);
            if (bakedSymbol) label.gameObject.SetActive(false);
        }

        private void BuildBranch(int skill, float center)
        {
            var pale = new Color32(239, 225, 193, 255);
            Label(skillsPage, "BranchTitle", ShortNames[skill], 22, center - 100, 224, 200, 28).color = pale;
            branchRanks[skill] = Label(skillsPage, "BranchRank", "", 18, center - 100, 253, 200, 24);
            branchRanks[skill].color = new Color32(185, 171, 151, 255);
            int max = PlayerProgression.MaxRank((PlayerProgression.Skill)skill);
            for (int tier = 0; tier < max; tier++)
            {
                float y = 284 + tier * 125;
                if (tier > 0)
                {
                    links[skill, tier] = MenuKit.NewImage(skillsPage, "RankLink", null, pale);
                    Place(links[skill, tier].rectTransform, center - 2, y - 25, 4, 25);
                }
                int rankIndex = tier;
                var panel = MenuKit.NewImage(skillsPage, Names[skill] + " Rank " + (tier + 1), null, pale, true);
                Place(panel.rectTransform, center - 38, y, 76, 76);
                nodePanels[skill, tier] = panel;
                nodeEdges[skill, tier] = panel.gameObject.AddComponent<Outline>();
                var button = panel.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = panel;
                nodes[skill, tier] = button;
                button.onClick.AddListener(() => ChooseNode(skill, rankIndex));
                if (skillEmblems != null && skill < skillEmblems.Length)
                    Picture(panel.transform, "Icon", skillEmblems[skill], 15, 9, 46, 44).color = new Color32(248, 221, 170, 255);
                Label(panel.transform, "Grade", new[] { "I", "II", "III" }[tier], 18, 4, 54, 68, 20).color = new Color32(255, 242, 213, 255);
                nodeLabels[skill, tier] = Label(skillsPage, "RankState", "", 18, center - 90, y + 78, 180, 22);
            }
        }
        private void BuildExchange()
        {
            tradePage = Page("CoinExchange", 1320, 825);
            var background = tradePage.GetComponent<Image>();
            if (tradePanelArt != null) { background.sprite = tradePanelArt; background.type = Image.Type.Simple; }
            else Picture(tradePage, "Broker", traderArt, 40, 120, 400, 580);
            var title = Label(tradePage, "BrokerTitle", "The Veiled Broker", 36, 500, 82, 650, 56, TextAlignmentOptions.MidlineLeft);
            title.characterSpacing = 1f;
            Label(tradePage, "Purpose", "Training and supplies for the road", 20, 500, 133, 650, 30, TextAlignmentOptions.MidlineLeft).color = Red;
            var wallet = MenuKit.NewRect("Wallet", tradePage);
            Place(wallet, 500, 170, 340, 90);
            var walletFrame = MenuKit.NewImage(wallet, "BalanceBar", MenuKit.RightRoundedBar, new Color32(62, 47, 37, 220));
            walletFrame.type = Image.Type.Sliced;
            walletFrame.pixelsPerUnitMultiplier = 40f / 66f;
            Place(walletFrame.rectTransform, 30, 45, 304, 66);
            walletFrame.rectTransform.pivot = Vector2.one * 0.5f;
            walletFrame.rectTransform.anchoredPosition = new Vector2(182, -45);
            Picture(wallet, "Coin", coinArt, 0, 13, 64, 64);
            Label(wallet, "Caption", "Your coins", 16, 85, 18, 210, 22, TextAlignmentOptions.MidlineLeft).color = new Color32(225, 208, 175, 255);
            tradeCoins = Label(wallet, "Balance", "", 28, 85, 42, 210, 35, TextAlignmentOptions.MidlineLeft);
            tradeCoins.color = new Color32(255, 243, 216, 255);
            var points = MenuKit.NewRect("Points", tradePage);
            Place(points, 858, 170, 342, 90);
            var pointsFrame = MenuKit.NewImage(points, "BalanceBar", MenuKit.RightRoundedBar, new Color32(62, 47, 37, 220));
            pointsFrame.type = Image.Type.Sliced;
            pointsFrame.pixelsPerUnitMultiplier = 40f / 66f;
            Place(pointsFrame.rectTransform, 30, 45, 304, 66);
            pointsFrame.rectTransform.pivot = Vector2.one * 0.5f;
            pointsFrame.rectTransform.anchoredPosition = new Vector2(182, -45);
            Picture(points, "SkillPoint", skillPointIcon, 0, 13, 64, 64);
            Label(points, "Caption", "Skill points", 16, 85, 18, 210, 22, TextAlignmentOptions.MidlineLeft).color = new Color32(225, 208, 175, 255);
            tradePoints = Label(points, "Balance", "", 28, 85, 42, 210, 35, TextAlignmentOptions.MidlineLeft);
            tradePoints.color = new Color32(255, 243, 216, 255);
            BuildTradeOffer(false, 500);
            BuildTradeOffer(true, 862);
            tradeStatus = Label(tradePage, "Status", "", 20, 500, 659, 702, 52);
            tradeStatus.color = new Color32(67, 105, 82, 255);
            Label(tradePage, "ExchangeHint", "Esc to close   /   Use skill points in Skills", 18, 500, 721, 702, 32);
            tradeClose = MakeButton(tradePage, "X", 1230, 55, 44, 44, Close, true);
        }

        private void BuildTradeOffer(bool medicine, float x)
        {
            int index = medicine ? 1 : 0;
            Color accent = medicine ? new Color32(56, 108, 83, 255) : Red;
            var card = MenuKit.NewRect(medicine ? "HealingOffer" : "SkillPointOffer", tradePage);
            Place(card, x, 286, 340, 356);
            var face = MenuKit.NewImage(card, "Panel", null, new Color(1f, 0.98f, 0.9f, 0.72f));
            MenuKit.Stretch(face.rectTransform);
            var edge = face.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(accent.r, accent.g, accent.b, 0.3f);
            edge.effectDistance = new Vector2(1, -1);
            var line = MenuKit.NewImage(card, "Accent", null, accent);
            Place(line.rectTransform, 0, 0, 340, 4);
            var title = Label(card, "OfferTitle", medicine ? "Healing gourd" : "Skill point", 26, 20, 18, 300, 38);
            title.fontStyle = FontStyles.Bold;
            title.color = accent;
            var pedestal = MenuKit.NewImage(card, "IconGround", MenuKit.RightRoundedBar, new Color(accent.r, accent.g, accent.b, 0.09f));
            Place(pedestal.rectTransform, 102, 146, 136, 12);
            tradeRewards[index] = Picture(card, "Reward", medicine ? medicineArt : skillPointIcon, 112, 66, 116, 96).rectTransform;
            Label(card, "Quantity", "+1", 22, 250, 92, 60, 30).color = accent;
            tradeOwned[index] = Label(card, "Owned", "", 17, 20, 171, 300, 26);
            Label(card, "Description", medicine ? "Restore 50% health with " + GameInput.Get(GameInput.Action.Heal) + "."
                : "Choose an upgrade in Skills.", 18, 20, 204, 300, 36);
            var rule = MenuKit.NewImage(card, "PriceRule", null, new Color(accent.r, accent.g, accent.b, 0.16f));
            Place(rule.rectTransform, 20, 244, 300, 1);
            Picture(card, "CostCoin", coinArt, 20, 254, 26, 26);
            tradeCosts[index] = Label(card, "Price", "", 21, 55, 250, 120, 34, TextAlignmentOptions.MidlineLeft);
            tradeCosts[index].fontStyle = FontStyles.Bold;
            tradeAfter[index] = Label(card, "AfterTrade", "", 15, 174, 254, 146, 26, TextAlignmentOptions.MidlineRight);
            var shadow = MenuKit.NewImage(card, "ButtonBase", null, new Color(0, 0, 0, 0.2f));
            Place(shadow.rectTransform, 20, 298, 300, 48);
            var button = MakeButton(card, "Convert coins", 20, 294, 300, 48, () => Trade(medicine), true);
            convertButtons[index] = button;
            var colors = button.colors;
            colors.normalColor = accent;
            colors.highlightedColor = Color.Lerp(accent, Color.white, 0.18f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Color.Lerp(accent, Color.black, 0.2f);
            colors.disabledColor = new Color32(101, 91, 76, 255);
            button.colors = colors;
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.fontStyle = FontStyles.Bold;
            text.fontSizeMax = MenuKit.UsesPressStart ? 14 : 22;
            text.characterSpacing = 0.5f;
            var light = MenuKit.NewImage(button.transform, "TopLight", null, new Color(1f, 1f, 1f, 0.16f));
            Place(light.rectTransform, 1, 1, 298, 1);
        }
        private void OnDisable() => Close();
        private void OnDestroy()
        {
            Close();
            PlayerProgression.Changed -= Refresh;
            PlayerProgression.LeveledUp -= OnLevelUp;
            if (xpFill != null && xpFill.sprite != null) Destroy(xpFill.sprite);
            if (canvasRoot != null) Destroy(canvasRoot);
        }
    }
}
