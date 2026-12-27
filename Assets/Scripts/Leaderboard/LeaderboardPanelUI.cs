using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Always-visible procedural UGUI Leaderboard side panel mounted inside
/// <see cref="GameMenuUI"/>'s Main Menu and End Screen.
/// Styled to match GameMenuUI's obsidian/gold palette with clean, non-overlapping tabular layout.
/// </summary>
public class LeaderboardPanelUI : MonoBehaviour
{
    static LeaderboardPanelUI activeEditingPanel;

    /// <summary>True while the player is typing a custom display name in any leaderboard panel.</summary>
    public static bool IsEditingName => activeEditingPanel != null;

    // Palette matching GameMenuUI
    static readonly Color ColPanelBg        = new Color(0.050f, 0.055f, 0.088f, 0.94f);
    static readonly Color ColRowEven        = new Color(0.080f, 0.086f, 0.132f, 0.62f);
    static readonly Color ColRowOdd         = new Color(0.062f, 0.066f, 0.105f, 0.45f);
    static readonly Color ColRowLocal       = new Color(0.125f, 0.175f, 0.230f, 0.85f);
    static readonly Color ColButtonIdle     = new Color(0.095f, 0.102f, 0.155f, 0.92f);
    static readonly Color ColInputBg        = new Color(0.032f, 0.036f, 0.058f, 0.98f);
    static readonly Color ColBorderGold     = new Color(0.84f, 0.69f, 0.35f, 0.95f);
    static readonly Color ColBorderMuted    = new Color(0.45f, 0.42f, 0.36f, 0.48f);
    static readonly Color ColBorderCyan     = new Color(0.42f, 0.84f, 1.00f, 0.95f);
    static readonly Color ColTextPrimary    = new Color(0.95f, 0.92f, 0.84f, 1.00f);
    static readonly Color ColTextGold       = new Color(0.90f, 0.76f, 0.42f, 1.00f);
    static readonly Color ColTextSilver     = new Color(0.82f, 0.85f, 0.90f, 1.00f);
    static readonly Color ColTextBronze     = new Color(0.85f, 0.58f, 0.36f, 1.00f);
    static readonly Color ColTextMuted      = new Color(0.68f, 0.70f, 0.78f, 0.92f);
    static readonly Color ColTextCyan       = new Color(0.55f, 0.88f, 1.00f, 1.00f);
    static readonly Color ColTextEmerald    = new Color(0.52f, 0.92f, 0.66f, 1.00f);
    static readonly Color ColTextCrimson    = new Color(0.94f, 0.38f, 0.34f, 1.00f);

    // Column widths (shared between headers and rows so columns align pixel-perfectly)
    const float ColRankWidth  = 56f;
    const float ColDiffWidth  = 98f;
    const float ColRoundWidth = 68f;
    const float ColKillsWidth = 62f;

    Sprite spritePanel;
    Sprite spriteFrame;
    Sprite spriteDivider;
    Action onClickSfx;
    Action onBackSfx;
    bool isEndScreenVariant;

    // Header & Name Editor
    Button refreshBtn;
    Text refreshBtnLabel;
    GameObject nameViewRow;
    Text playerNameText;
    Button editNameBtn;
    GameObject nameEditRow;
    InputField nameInputField;
    Button saveNameBtn;
    Button cancelNameBtn;
    Text nameFeedbackText;

    // Difficulty tabs
    struct TabUI
    {
        public EnemyDifficultyTier tier;
        public Button button;
        public Text label;
        public Image underline;
    }
    readonly List<TabUI> difficultyTabs = new List<TabUI>();

    // Entries list & status overlay
    RectTransform rowsContainer;
    ScrollRect scrollRect;
    GameObject stateOverlayGO;
    Text stateMessageText;
    Button stateRetryBtn;
    readonly List<GameObject> spawnedRows = new List<GameObject>();

    // Footer & End-Screen submission status
    Text footerRankText;
    Text submitStatusText;

    // State
    EnemyDifficultyTier selectedTier = EnemyDifficultyTier.Normal;
    int fetchVersion;
    bool isFetching;
    bool isSavingName;
    bool built;

    // Crisp fonts: Heading (normal weight, never faux-bold) for title/buttons; Fallback clean sans for dense table data.
    static Font HeaderFont => GameFonts.Heading != null ? GameFonts.Heading : GameFonts.Fallback;
    static Font TableFont => GameFonts.Fallback;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        activeEditingPanel = null;
    }

    /// <summary>Creates and attaches a styled Leaderboard Side Panel under <paramref name="parent"/>.</summary>
    public static LeaderboardPanelUI Create(
        Transform parent,
        Vector2 anchorPos,
        Vector2 size,
        Sprite panelSprite,
        Sprite frameSprite,
        Sprite dividerSprite,
        Action clickSfx,
        Action backSfx,
        bool endScreenVariant)
    {
        var go = new GameObject(endScreenVariant ? "EndLeaderboardPanel" : "MainLeaderboardPanel",
            typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchorPos;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;

        var ui = go.AddComponent<LeaderboardPanelUI>();
        ui.spritePanel = panelSprite;
        ui.spriteFrame = frameSprite;
        ui.spriteDivider = dividerSprite;
        ui.onClickSfx = clickSfx;
        ui.onBackSfx = backSfx;
        ui.isEndScreenVariant = endScreenVariant;
        ui.BuildUI();
        return ui;
    }

    void OnEnable()
    {
        UgsLeaderboardService.OnLeaderboardUpdated += HandleExternalLeaderboardUpdated;
        UgsLeaderboardService.OnPlayerNameChanged += HandleExternalNameChanged;
    }

    void OnDisable()
    {
        UgsLeaderboardService.OnLeaderboardUpdated -= HandleExternalLeaderboardUpdated;
        UgsLeaderboardService.OnPlayerNameChanged -= HandleExternalNameChanged;
        if (activeEditingPanel == this)
            ExitNameEditMode(clearFeedback: true);
    }

    void OnDestroy()
    {
        if (activeEditingPanel == this)
            activeEditingPanel = null;
    }

    void Update()
    {
        if (activeEditingPanel != this) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            onBackSfx?.Invoke();
            ExitNameEditMode(clearFeedback: true);
        }
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            if (!isSavingName)
                _ = SaveEditedNameAsync();
        }
    }

    // ==================== PUBLIC API ====================

    /// <summary>Called when the parent menu view opens. Selects <paramref name="tier"/> and fetches fresh data.</summary>
    public void OnPanelShown(EnemyDifficultyTier tier, bool forceRefresh = false)
    {
        if (!built) return;
        selectedTier = tier;
        SetSubmitStatus(string.Empty, ColTextMuted);
        RefreshTabVisuals();
        RefreshPlayerIdentityLabel();
        _ = FetchAndRenderAsync(forceRefresh);
    }

    /// <summary>
    /// Called on the End Screen: displays submitting feedback, submits the completed run to UGS,
    /// then refreshes the board so the player sees their updated rank immediately.
    /// </summary>
    public void OnPanelShownAndSubmitRun(int roundReached, int totalKills, EnemyDifficultyTier tier)
    {
        if (!built) return;
        selectedTier = tier;
        RefreshTabVisuals();
        RefreshPlayerIdentityLabel();
        _ = SubmitThenFetchAsync(roundReached, totalKills, tier);
    }

    // ==================== ASYNC FLOWS ====================

    async Task SubmitThenFetchAsync(int roundReached, int totalKills, EnemyDifficultyTier tier)
    {
        if (TutorialMode.Active || roundReached < 1)
        {
            SetSubmitStatus("Tutorial runs are not ranked", ColTextMuted);
            await FetchAndRenderAsync(forceRefresh: false);
            return;
        }

        SetSubmitStatus("Submitting run to leaderboard...", ColTextCyan);
        var svc = UgsLeaderboardService.EnsureInstance();

        if (svc.TryGetCachedSnapshot(tier, out var cached))
            RenderSnapshot(cached);
        else
            ShowStateOverlay("Syncing score...", showRetry: false);

        ScoreSubmitResult submit = await svc.SubmitRunAsync(roundReached, totalKills, tier, forceSubmit: true);
        if (!this || !gameObject) return;

        if (submit.Success)
        {
            string rankPart = submit.Rank > 0 ? $"  •  Rank #{submit.Rank}" : string.Empty;
            SetSubmitStatus($"Run recorded: Round {submit.Round}{rankPart}", ColTextEmerald);
        }
        else
        {
            SetSubmitStatus(string.IsNullOrEmpty(submit.ErrorMessage) ? "Could not submit score" : submit.ErrorMessage, ColTextCrimson);
        }

        await FetchAndRenderAsync(forceRefresh: true);
    }

    async Task FetchAndRenderAsync(bool forceRefresh)
    {
        int myVersion = ++fetchVersion;
        EnemyDifficultyTier targetTier = selectedTier;
        isFetching = true;
        UpdateRefreshButtonLabel();

        var svc = UgsLeaderboardService.EnsureInstance();
        if (!forceRefresh && svc.TryGetCachedSnapshot(targetTier, out var cached))
        {
            RenderSnapshot(cached);
        }
        else if (spawnedRows.Count == 0)
        {
            ShowStateOverlay("Connecting to leaderboard...", showRetry: false);
        }

        LeaderboardSnapshot snapshot = await svc.FetchBoardAsync(targetTier, forceRefresh);
        if (!this || !gameObject || myVersion != fetchVersion) return;

        isFetching = false;
        UpdateRefreshButtonLabel();
        RefreshPlayerIdentityLabel();
        RenderSnapshot(snapshot);
    }

    async Task SaveEditedNameAsync()
    {
        if (isSavingName || nameInputField == null) return;
        string raw = nameInputField.text;

        string sanitized = UgsLeaderboardService.SanitizePlayerName(raw, out string validationError);
        if (string.IsNullOrEmpty(sanitized))
        {
            SetNameFeedback(validationError, ColTextCrimson);
            return;
        }

        isSavingName = true;
        SetNameFeedback("Saving name...", ColTextCyan);
        if (saveNameBtn != null) saveNameBtn.interactable = false;

        var svc = UgsLeaderboardService.EnsureInstance();
        NameUpdateResult res = await svc.UpdateDisplayNameAsync(sanitized);
        if (!this || !gameObject) return;

        isSavingName = false;
        if (saveNameBtn != null) saveNameBtn.interactable = true;

        if (res.Success)
        {
            onClickSfx?.Invoke();
            ExitNameEditMode(clearFeedback: false);
            RefreshPlayerIdentityLabel();
            SetNameFeedback($"Updated to {res.FullPlayerName}", ColTextEmerald);
            _ = FetchAndRenderAsync(forceRefresh: true);
        }
        else
        {
            SetNameFeedback(string.IsNullOrEmpty(res.ErrorMessage) ? "Failed to update name" : res.ErrorMessage, ColTextCrimson);
        }
    }

    void HandleExternalLeaderboardUpdated(EnemyDifficultyTier updatedTier)
    {
        if (!gameObject.activeInHierarchy) return;
        if ((updatedTier == selectedTier || !LeaderboardConfig.UsePerDifficultyBoards) && !isFetching)
            _ = FetchAndRenderAsync(forceRefresh: true);
    }

    void HandleExternalNameChanged(string newFullName)
    {
        if (!built) return;
        RefreshPlayerIdentityLabel();
    }

    // ==================== RENDERING ====================

    void RenderSnapshot(LeaderboardSnapshot snapshot)
    {
        ClearRows();

        if (snapshot == null)
        {
            ShowStateOverlay("Unable to load leaderboard", showRetry: true);
            UpdateFooter(null);
            return;
        }

        if (snapshot.HasError)
        {
            ShowStateOverlay(snapshot.ErrorMessage, showRetry: true);
            UpdateFooter(null);
            return;
        }

        if (snapshot.TopEntries.Count == 0)
        {
            ShowStateOverlay("No records yet — be the first!", showRetry: false);
            UpdateFooter(snapshot.LocalPlayerEntry);
            return;
        }

        HideStateOverlay();
        for (int i = 0; i < snapshot.TopEntries.Count; i++)
        {
            CreateEntryRow(snapshot.TopEntries[i], i);
        }

        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;

        UpdateFooter(snapshot.LocalPlayerEntry);
    }

    void ClearRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null) Destroy(spawnedRows[i]);
        }
        spawnedRows.Clear();
    }

    void ShowStateOverlay(string message, bool showRetry)
    {
        if (stateOverlayGO != null) stateOverlayGO.SetActive(true);
        if (stateMessageText != null) stateMessageText.text = message;
        if (stateRetryBtn != null) stateRetryBtn.gameObject.SetActive(showRetry);
    }

    void HideStateOverlay()
    {
        if (stateOverlayGO != null) stateOverlayGO.SetActive(false);
    }

    void UpdateFooter(LeaderboardRowData? self)
    {
        if (footerRankText == null) return;
        if (self.HasValue)
        {
            var r = self.Value;
            footerRankText.text = $"Your Best:  #{r.Rank}   •   Round {r.Round}   •   {r.Kills} Kills";
            footerRankText.color = ColTextGold;
        }
        else
        {
            footerRankText.text = "Your Rank: Unranked   •   Complete a run to enter";
            footerRankText.color = ColTextMuted;
        }
    }

    void RefreshPlayerIdentityLabel()
    {
        if (playerNameText == null) return;
        var svc = UgsLeaderboardService.Instance;
        string full = svc != null ? svc.LocalFullPlayerName : string.Empty;
        playerNameText.text = string.IsNullOrEmpty(full)
            ? "You: Signing in..."
            : $"You: {TruncateWithEllipsis(full, 28)}";
    }

    void RefreshTabVisuals()
    {
        for (int i = 0; i < difficultyTabs.Count; i++)
        {
            var tab = difficultyTabs[i];
            bool active = tab.tier == selectedTier;
            Color accent = LeaderboardDifficultyAdapter.GetBadgeColor(tab.tier);
            if (tab.underline != null)
            {
                tab.underline.enabled = active;
                tab.underline.color = accent;
            }
            if (tab.label != null)
                tab.label.color = active ? accent : ColTextMuted;
        }
    }

    void UpdateRefreshButtonLabel()
    {
        if (refreshBtnLabel != null)
            refreshBtnLabel.text = isFetching ? "..." : "REFRESH";
        if (refreshBtn != null)
            refreshBtn.interactable = !isFetching;
    }

    void EnterNameEditMode()
    {
        if (activeEditingPanel != null && activeEditingPanel != this)
            activeEditingPanel.ExitNameEditMode(clearFeedback: true);

        activeEditingPanel = this;
        if (nameViewRow != null) nameViewRow.SetActive(false);
        if (nameEditRow != null) nameEditRow.SetActive(true);

        if (nameInputField != null)
        {
            var svc = UgsLeaderboardService.Instance;
            nameInputField.text = svc != null ? svc.LocalDisplayName : string.Empty;
            nameInputField.ActivateInputField();
            nameInputField.Select();
        }

        SetNameFeedback("2–18 chars (no spaces)  •  Enter to save", ColTextMuted);
    }

    void ExitNameEditMode(bool clearFeedback)
    {
        if (activeEditingPanel == this)
            activeEditingPanel = null;

        if (nameEditRow != null) nameEditRow.SetActive(false);
        if (nameViewRow != null) nameViewRow.SetActive(true);
        if (clearFeedback) SetNameFeedback(string.Empty, ColTextMuted);
    }

    void SetNameFeedback(string msg, Color col)
    {
        if (nameFeedbackText == null) return;
        bool hasMsg = !string.IsNullOrEmpty(msg);
        nameFeedbackText.gameObject.SetActive(hasMsg);
        nameFeedbackText.text = msg ?? string.Empty;
        nameFeedbackText.color = col;
    }

    void SetSubmitStatus(string msg, Color col)
    {
        if (submitStatusText == null) return;
        bool hasMsg = !string.IsNullOrEmpty(msg);
        submitStatusText.gameObject.SetActive(hasMsg);
        submitStatusText.text = msg ?? string.Empty;
        submitStatusText.color = col;
    }

    // ==================== PROCEDURAL UI CONSTRUCTION ====================

    void BuildUI()
    {
        if (built) return;
        built = true;

        var bg = GetComponent<Image>();
        if (spritePanel != null)
        {
            bg.sprite = spritePanel;
            bg.type = Image.Type.Sliced;
        }
        bg.color = ColPanelBg;

        CreateBorderOverlay(transform as RectTransform, ColBorderGold);

        var rootVlg = gameObject.AddComponent<VerticalLayoutGroup>();
        rootVlg.padding = new RectOffset(22, 22, 18, 16);
        rootVlg.spacing = 8f;
        rootVlg.childAlignment = TextAnchor.UpperCenter;
        rootVlg.childControlWidth = true;
        rootVlg.childControlHeight = true;
        rootVlg.childForceExpandWidth = true;
        rootVlg.childForceExpandHeight = false;

        BuildHeaderRow();
        BuildDivider(3f, ColBorderGold);
        BuildIdentitySection();
        if (LeaderboardConfig.UsePerDifficultyBoards)
            BuildDifficultyTabs();
        BuildColumnHeaders();
        BuildScrollViewport();
        BuildFooterSection();
    }

    void BuildHeaderRow()
    {
        var rowGO = new GameObject("HeaderRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowGO.transform.SetParent(transform, false);
        AddFixedHeight(rowGO, 38f);

        var hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var title = CreateText("Title", rowGO.transform as RectTransform, "GLOBAL LEADERBOARD", 23,
            HeaderFont, TextAnchor.MiddleLeft, ColTextPrimary, FontStyle.Normal, withShadow: true);
        AddFlexWidth(title.gameObject, 240f);

        refreshBtn = CreateCompactButton("RefreshBtn", rowGO.transform, "REFRESH", 104f, 32f, out refreshBtnLabel, () =>
        {
            onClickSfx?.Invoke();
            _ = FetchAndRenderAsync(forceRefresh: true);
        });
    }

    void BuildIdentitySection()
    {
        // View mode row
        nameViewRow = new GameObject("NameViewRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        nameViewRow.transform.SetParent(transform, false);
        AddFixedHeight(nameViewRow, 34f);

        var vHlg = nameViewRow.GetComponent<HorizontalLayoutGroup>();
        vHlg.spacing = 10f;
        vHlg.childAlignment = TextAnchor.MiddleLeft;
        vHlg.childControlWidth = true;
        vHlg.childControlHeight = true;
        vHlg.childForceExpandWidth = false;
        vHlg.childForceExpandHeight = false;

        var nameClip = CreateClippedCell("NameClip", nameViewRow.transform);
        AddFlexWidth(nameClip.gameObject, 200f);

        playerNameText = CreateText("PlayerName", nameClip, "You: Signing in...", 16,
            TableFont, TextAnchor.MiddleLeft, ColTextCyan, FontStyle.Normal, withShadow: false);
        StretchFull(playerNameText.rectTransform);
        playerNameText.horizontalOverflow = HorizontalWrapMode.Overflow;

        editNameBtn = CreateCompactButton("EditNameBtn", nameViewRow.transform, "EDIT NAME", 108f, 30f, out _, () =>
        {
            onClickSfx?.Invoke();
            EnterNameEditMode();
        });

        // Edit mode row (hidden by default)
        nameEditRow = new GameObject("NameEditRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        nameEditRow.transform.SetParent(transform, false);
        AddFixedHeight(nameEditRow, 34f);

        var eHlg = nameEditRow.GetComponent<HorizontalLayoutGroup>();
        eHlg.spacing = 8f;
        eHlg.childAlignment = TextAnchor.MiddleLeft;
        eHlg.childControlWidth = true;
        eHlg.childControlHeight = true;
        eHlg.childForceExpandWidth = false;
        eHlg.childForceExpandHeight = false;

        nameInputField = CreateNameInputField(nameEditRow.transform);
        AddFlexWidth(nameInputField.gameObject, 200f);

        saveNameBtn = CreateCompactButton("SaveNameBtn", nameEditRow.transform, "SAVE", 76f, 32f, out _, () =>
        {
            _ = SaveEditedNameAsync();
        });

        cancelNameBtn = CreateCompactButton("CancelNameBtn", nameEditRow.transform, "CANCEL", 84f, 32f, out _, () =>
        {
            onBackSfx?.Invoke();
            ExitNameEditMode(clearFeedback: true);
        });
        nameEditRow.SetActive(false);

        // Compact inline feedback line (hidden when empty so it doesn't waste vertical space)
        nameFeedbackText = CreateText("NameFeedback", transform as RectTransform, "", 13,
            TableFont, TextAnchor.MiddleLeft, ColTextMuted, FontStyle.Normal, withShadow: false);
        AddFixedHeight(nameFeedbackText.gameObject, 18f);
        nameFeedbackText.gameObject.SetActive(false);
    }

    void BuildDifficultyTabs()
    {
        var rowGO = new GameObject("DifficultyTabsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowGO.transform.SetParent(transform, false);
        AddFixedHeight(rowGO, 36f);

        var hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var tiers = LeaderboardDifficultyAdapter.AllTiers;
        for (int i = 0; i < tiers.Length; i++)
        {
            EnemyDifficultyTier tier = tiers[i];
            var tabGO = new GameObject("Tab_" + tier, typeof(RectTransform), typeof(Image), typeof(Button));
            tabGO.transform.SetParent(rowGO.transform, false);

            var bg = tabGO.GetComponent<Image>();
            if (spritePanel != null) { bg.sprite = spritePanel; bg.type = Image.Type.Sliced; }
            bg.color = ColButtonIdle;

            CreateBorderOverlay(tabGO.transform as RectTransform, ColBorderMuted);

            var lbl = CreateText("Label", tabGO.transform as RectTransform,
                LeaderboardDifficultyAdapter.GetShortLabel(tier), 14, HeaderFont,
                TextAnchor.MiddleCenter, ColTextMuted, FontStyle.Normal, withShadow: false);
            StretchFull(lbl.rectTransform);

            var ulGO = new GameObject("Underline", typeof(RectTransform), typeof(Image));
            ulGO.transform.SetParent(tabGO.transform, false);
            var ulRT = ulGO.GetComponent<RectTransform>();
            ulRT.anchorMin = new Vector2(0.08f, 0f);
            ulRT.anchorMax = new Vector2(0.92f, 0f);
            ulRT.pivot = new Vector2(0.5f, 0f);
            ulRT.anchoredPosition = new Vector2(0f, 2f);
            ulRT.sizeDelta = new Vector2(0f, 3f);
            var ulImg = ulGO.GetComponent<Image>();
            ulImg.color = ColBorderGold;
            ulImg.raycastTarget = false;

            var btn = tabGO.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (selectedTier == tier) return;
                onClickSfx?.Invoke();
                selectedTier = tier;
                RefreshTabVisuals();
                _ = FetchAndRenderAsync(forceRefresh: false);
            });

            difficultyTabs.Add(new TabUI
            {
                tier = tier,
                button = btn,
                label = lbl,
                underline = ulImg
            });
        }

        RefreshTabVisuals();
    }

    void BuildColumnHeaders()
    {
        var rowGO = new GameObject("ColumnHeaders", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowGO.transform.SetParent(transform, false);
        AddFixedHeight(rowGO, 22f);

        var hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(16, 16, 0, 0);
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        CreateColumnHeaderText(rowGO.transform as RectTransform, "RANK", ColRankWidth, TextAnchor.MiddleLeft);

        var playerHdr = CreateText("Hdr_PLAYER", rowGO.transform as RectTransform, "PLAYER", 13,
            TableFont, TextAnchor.MiddleLeft, ColTextMuted, FontStyle.Normal, withShadow: false);
        AddFlexWidth(playerHdr.gameObject, 120f);

        if (!LeaderboardConfig.UsePerDifficultyBoards)
            CreateColumnHeaderText(rowGO.transform as RectTransform, "DIFF", ColDiffWidth, TextAnchor.MiddleCenter);

        CreateColumnHeaderText(rowGO.transform as RectTransform, "ROUND", ColRoundWidth, TextAnchor.MiddleRight);
        CreateColumnHeaderText(rowGO.transform as RectTransform, "KILLS", ColKillsWidth, TextAnchor.MiddleRight);
    }

    void BuildScrollViewport()
    {
        var viewportGO = new GameObject("EntriesViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
        viewportGO.transform.SetParent(transform, false);

        var le = viewportGO.GetComponent<LayoutElement>();
        le.flexibleHeight = 1f;
        le.minHeight = 200f;

        var vpBg = viewportGO.GetComponent<Image>();
        vpBg.color = new Color(0.025f, 0.028f, 0.048f, 0.72f);

        var contentGO = new GameObject("RowsContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGO.transform.SetParent(viewportGO.transform, false);
        rowsContainer = contentGO.GetComponent<RectTransform>();
        rowsContainer.anchorMin = new Vector2(0f, 1f);
        rowsContainer.anchorMax = new Vector2(1f, 1f);
        rowsContainer.pivot = new Vector2(0.5f, 1f);
        rowsContainer.anchoredPosition = Vector2.zero;
        rowsContainer.sizeDelta = new Vector2(0f, 0f);

        var vlg = contentGO.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(6, 6, 6, 6);
        vlg.spacing = 4f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = contentGO.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect = viewportGO.GetComponent<ScrollRect>();
        scrollRect.viewport = viewportGO.GetComponent<RectTransform>();
        scrollRect.content = rowsContainer;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 28f;

        // Centered state overlay (Loading / Empty / Error + Retry)
        stateOverlayGO = new GameObject("StateOverlay", typeof(RectTransform), typeof(VerticalLayoutGroup));
        stateOverlayGO.transform.SetParent(viewportGO.transform, false);
        var stRT = stateOverlayGO.GetComponent<RectTransform>();
        stRT.anchorMin = stRT.anchorMax = new Vector2(0.5f, 0.5f);
        stRT.pivot = new Vector2(0.5f, 0.5f);
        stRT.sizeDelta = new Vector2(520f, 110f);

        var stVlg = stateOverlayGO.GetComponent<VerticalLayoutGroup>();
        stVlg.spacing = 12f;
        stVlg.childAlignment = TextAnchor.MiddleCenter;
        stVlg.childControlWidth = false;
        stVlg.childControlHeight = false;

        stateMessageText = CreateText("StateMessage", stRT, "Connecting to leaderboard...", 16,
            TableFont, TextAnchor.MiddleCenter, ColTextMuted, FontStyle.Normal, withShadow: false);
        stateMessageText.rectTransform.sizeDelta = new Vector2(500f, 40f);
        stateMessageText.horizontalOverflow = HorizontalWrapMode.Wrap;

        stateRetryBtn = CreateCompactButton("RetryBtn", stRT, "RETRY", 126f, 34f, out _, () =>
        {
            onClickSfx?.Invoke();
            _ = FetchAndRenderAsync(forceRefresh: true);
        });
        stateRetryBtn.gameObject.SetActive(false);
    }

    void BuildFooterSection()
    {
        BuildDivider(2f, ColBorderMuted);

        var footerBox = new GameObject("FooterSelfRow", typeof(RectTransform), typeof(Image));
        footerBox.transform.SetParent(transform, false);
        AddFixedHeight(footerBox, 38f);
        var fBg = footerBox.GetComponent<Image>();
        fBg.color = new Color(0.085f, 0.092f, 0.145f, 0.85f);

        footerRankText = CreateText("FooterRank", footerBox.transform as RectTransform,
            "Your Rank: ...", 16, TableFont, TextAnchor.MiddleCenter, ColTextGold, FontStyle.Normal, withShadow: false);
        StretchFull(footerRankText.rectTransform);

        if (isEndScreenVariant)
        {
            submitStatusText = CreateText("SubmitStatus", transform as RectTransform, "", 14,
                TableFont, TextAnchor.MiddleCenter, ColTextEmerald, FontStyle.Normal, withShadow: false);
            AddFixedHeight(submitStatusText.gameObject, 22f);
            submitStatusText.gameObject.SetActive(false);
        }
    }

    void CreateEntryRow(LeaderboardRowData data, int index)
    {
        var rowGO = new GameObject("Row_" + data.Rank, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
        rowGO.transform.SetParent(rowsContainer, false);
        rowGO.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 36f);

        var bg = rowGO.GetComponent<Image>();
        bg.color = data.IsLocalPlayer ? ColRowLocal : (index % 2 == 0 ? ColRowEven : ColRowOdd);
        bg.raycastTarget = false;

        if (data.IsLocalPlayer)
            CreateBorderOverlay(rowGO.transform as RectTransform, ColBorderCyan);

        var hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(10, 10, 2, 2);
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        Color rankCol = data.Rank == 1 ? ColTextGold
                      : data.Rank == 2 ? ColTextSilver
                      : data.Rank == 3 ? ColTextBronze
                      : (data.IsLocalPlayer ? ColTextCyan : ColTextMuted);

        var rankTxt = CreateText("Rank", rowGO.transform as RectTransform, "#" + data.Rank, 16,
            TableFont, TextAnchor.MiddleLeft, rankCol, FontStyle.Bold, withShadow: false);
        AddFixedWidth(rankTxt.gameObject, ColRankWidth);

        // Clipped player name cell so even long names can never bleed into the DIFF column
        var nameCell = CreateClippedCell("NameCell", rowGO.transform);
        AddFlexWidth(nameCell.gameObject, 120f);

        string safeName = TruncateWithEllipsis(data.DisplayName, data.IsLocalPlayer ? 15 : 19);
        string nameDisplay = data.IsLocalPlayer ? $"{safeName} (You)" : safeName;
        var nameTxt = CreateText("Name", nameCell, nameDisplay, 16,
            TableFont, TextAnchor.MiddleLeft, data.IsLocalPlayer ? ColTextCyan : ColTextPrimary,
            FontStyle.Normal, withShadow: false);
        StretchFull(nameTxt.rectTransform);
        nameTxt.horizontalOverflow = HorizontalWrapMode.Overflow;

        if (!LeaderboardConfig.UsePerDifficultyBoards)
        {
            var diffTxt = CreateText("Diff", rowGO.transform as RectTransform,
                LeaderboardDifficultyAdapter.GetShortLabel(data.Difficulty), 13,
                TableFont, TextAnchor.MiddleCenter,
                LeaderboardDifficultyAdapter.GetBadgeColor(data.Difficulty), FontStyle.Normal, withShadow: false);
            AddFixedWidth(diffTxt.gameObject, ColDiffWidth);
        }

        var roundTxt = CreateText("Round", rowGO.transform as RectTransform, "R" + data.Round, 16,
            TableFont, TextAnchor.MiddleRight, ColTextGold, FontStyle.Bold, withShadow: false);
        AddFixedWidth(roundTxt.gameObject, ColRoundWidth);

        var killsTxt = CreateText("Kills", rowGO.transform as RectTransform, data.Kills.ToString(), 15,
            TableFont, TextAnchor.MiddleRight, ColTextMuted, FontStyle.Normal, withShadow: false);
        AddFixedWidth(killsTxt.gameObject, ColKillsWidth);

        spawnedRows.Add(rowGO);
    }

    // ==================== SMALL UI HELPERS ====================

    InputField CreateNameInputField(Transform parent)
    {
        var go = new GameObject("NameInputField", typeof(RectTransform), typeof(Image), typeof(InputField));
        go.transform.SetParent(parent, false);

        var bg = go.GetComponent<Image>();
        if (spritePanel != null) { bg.sprite = spritePanel; bg.type = Image.Type.Sliced; }
        bg.color = ColInputBg;
        CreateBorderOverlay(go.transform as RectTransform, ColBorderCyan);

        var textGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
        textGO.transform.SetParent(go.transform, false);
        var textRT = textGO.GetComponent<RectTransform>();
        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = new Vector2(10f, 2f);
        textRT.offsetMax = new Vector2(-10f, -2f);
        var txt = textGO.GetComponent<Text>();
        txt.font = TableFont;
        txt.fontSize = 15;
        txt.alignment = TextAnchor.MiddleLeft;
        txt.color = ColTextPrimary;
        txt.supportRichText = false;

        var phGO = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
        phGO.transform.SetParent(go.transform, false);
        var phRT = phGO.GetComponent<RectTransform>();
        phRT.anchorMin = Vector2.zero;
        phRT.anchorMax = Vector2.one;
        phRT.offsetMin = new Vector2(10f, 2f);
        phRT.offsetMax = new Vector2(-10f, -2f);
        var ph = phGO.GetComponent<Text>();
        ph.font = TableFont;
        ph.fontSize = 14;
        ph.alignment = TextAnchor.MiddleLeft;
        ph.color = new Color(0.68f, 0.70f, 0.78f, 0.45f);
        ph.text = "Enter name...";

        var input = go.GetComponent<InputField>();
        input.textComponent = txt;
        input.placeholder = ph;
        input.characterLimit = 18;
        input.lineType = InputField.LineType.SingleLine;
        input.caretColor = ColTextCyan;
        input.selectionColor = new Color(0.42f, 0.84f, 1.00f, 0.30f);
        return input;
    }

    Button CreateCompactButton(string name, Transform parent, string label, float width, float height,
        out Text labelComp, Action onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(width, height);

        var le = go.AddComponent<LayoutElement>();
        le.minWidth = width;
        le.preferredWidth = width;
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleWidth = 0f;

        var bg = go.GetComponent<Image>();
        if (spritePanel != null) { bg.sprite = spritePanel; bg.type = Image.Type.Sliced; }
        bg.color = ColButtonIdle;

        CreateBorderOverlay(rt, ColBorderMuted);

        labelComp = CreateText("Label", rt, label, 13, HeaderFont, TextAnchor.MiddleCenter, ColTextPrimary, FontStyle.Normal, withShadow: false);
        StretchFull(labelComp.rectTransform);

        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.ColorTint;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.18f, 0.95f, 1f);
        colors.pressedColor = new Color(0.85f, 0.80f, 0.70f, 1f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        btn.colors = colors;
        btn.onClick.AddListener(() => onClick?.Invoke());
        return btn;
    }

    Text CreateColumnHeaderText(RectTransform parent, string label, float width, TextAnchor align)
    {
        var txt = CreateText("Hdr_" + label, parent, label, 13, TableFont, align, ColTextMuted, FontStyle.Normal, withShadow: false);
        AddFixedWidth(txt.gameObject, width);
        return txt;
    }

    void BuildDivider(float height, Color color)
    {
        var go = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        AddFixedHeight(go, height);
        var img = go.GetComponent<Image>();
        if (spriteDivider != null) img.sprite = spriteDivider;
        img.color = color;
        img.raycastTarget = false;
    }

    void CreateBorderOverlay(RectTransform parent, Color color)
    {
        if (spriteFrame == null) return;
        var go = new GameObject("Border", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        StretchFull(go.GetComponent<RectTransform>());
        go.GetComponent<LayoutElement>().ignoreLayout = true;

        var img = go.GetComponent<Image>();
        img.sprite = spriteFrame;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
    }

    static RectTransform CreateClippedCell(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RectMask2D));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static void AddFixedHeight(GameObject go, float height)
    {
        var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0f;
    }

    static void AddFixedWidth(GameObject go, float width)
    {
        var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        le.minWidth = width;
        le.preferredWidth = width;
        le.flexibleWidth = 0f;
    }

    static void AddFlexWidth(GameObject go, float minWidth)
    {
        var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
        le.minWidth = minWidth;
        le.flexibleWidth = 1f;
    }

    static string TruncateWithEllipsis(string value, int maxChars)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxChars) return value ?? string.Empty;
        return value.Substring(0, Math.Max(1, maxChars - 1)) + "…";
    }

    static Text CreateText(string name, RectTransform parent, string content, int fontSize, Font font,
        TextAnchor alignment, Color color, FontStyle style, bool withShadow)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.font = font != null ? font : GameFonts.Fallback;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.alignment = alignment;
        txt.color = color;
        txt.fontStyle = style;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        if (withShadow)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(1f, -1f);
        }
        return txt;
    }

    static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
