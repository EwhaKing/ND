using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public enum TutorialType
{
    Investigation,
    Refutation,
    Dialogue
}

[Serializable]
public class TutorialGuide
{
    [Tooltip("몇 번째 장에서 보여줄지 (1부터)")]
    public int page = 1;
    [Tooltip("비출 오브젝트의 이름 (Hierarchy에 보이는 이름 그대로)")]
    public string targetName;
    [Tooltip("대상 옆에 뜨는 짧은 문구. 비워두면 안 뜸")]
    public string label = "여기를 클릭";
    [Tooltip("켜면 플레이어가 대상을 직접 눌러야 다음으로 넘어감")]
    public bool mustClick = true;
    [Tooltip("논파 전용. 켜면 Enter를 눌러야 넘어가고, 진짜 단서 선택창이 열림. 창은 다음 장까지 열려 있다가 닫힘")]
    public bool openEvidence = false;
    [Tooltip("조사 전용. 켜면 대상(HitArea)을 클릭하거나 I를 눌러야 넘어가고, 진짜 인벤토리가 열림. 다음 장까지 열려 있다가 닫힘")]
    public bool openInventory = false;
    [Tooltip("조사 전용. 켜면 인벤토리의 첫 단서 칸을 비추고, 더블클릭해서 자세히 봐야 넘어감 (Target Name은 비워둬도 됨)")]
    public bool doubleClickSlot = false;
}

/// <summary>
/// 대화/조사/논파를 처음 할 때 한 번만 뜨는 안내창.
///
/// - 창이 조각조각 어긋났다가 맞춰지며 열리고, 문구가 타자 치듯 나온다 (문장부호 뒤에서는 잠깐 쉼)
/// - 출력 중 클릭: 한 번에 다 보여줌 / 다 나온 뒤 클릭: 다음 장
/// - 문구에서 [I]처럼 대괄호로 감싼 부분은 노란색으로 강조
/// - Guides를 채우면 해당 장에서 버튼이나 단서만 밝게 비추고, 직접 누르게 할 수 있다
/// - 창 배경, 글자 위치, 화살표는 실행할 때 코드가 배치하므로 씬에서 맞출 필요 없음
///
/// 항상 켜져 있는 TutorialUI 오브젝트에 붙이고, 자식 Panel만 켜고 끈다.
/// </summary>
public class TutorialUI : MonoBehaviour, IPointerClickHandler
{
    public static TutorialUI Instance { get; private set; }

    private const float Padding = 64f;
    private const float HeaderHeight = 64f;     // 쪽 번호가 들어가는 윗부분
    private const float FooterHeight = 60f;     // 화살표가 들어가는 아랫부분
    private const float LabelHeight = 52f;      // '여기를 클릭' 문구 높이
    private const float LabelGap = 34f;         // 대상과 문구 사이 간격
    private const float FrameHeight = 312f;     // Tutorial_Frame 그림의 기준 높이

    // Tutorial_Frame에서 장식이 있어 늘리면 안 되는 양쪽 비율 (가운데만 가로로 늘어난다)
    private const float FrameLeft = 368f / 1024f;
    private const float FrameRight = 150f / 1024f;

    // 창이 열릴 때 어긋나는 가로 조각들의 경계 (아래 0 ~ 위 1)
    private static readonly float[] StripEdges = { 0f, 0.14f, 0.22f, 0.36f, 0.45f, 0.6f, 0.7f, 0.86f, 1f };

    [Header("연결")]
    [SerializeField] private TutorialType type;
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text pageText;
    [SerializeField, TextArea(2, 5)] private string[] pages;
    [SerializeField] private TutorialGuide[] guides;

    [Header("창 모양")]
    [Tooltip("주변을 어둡게 하는 정도 (1이면 완전히 검정)")]
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.75f;
    [Tooltip("Tutorial_Frame.png")]
    [SerializeField] private Texture2D frameTexture;
    [SerializeField] private float boxWidth = 1100f;
    [Tooltip("화면 아래에서 창까지의 거리")]
    [SerializeField] private float boxBottom = 400f;
    [SerializeField] private float fontSize = 36f;
    [SerializeField] private Color accentColor = new Color(0.65f, 1f, 0.82f, 1f);
    [SerializeField] private Color highlightColor = new Color(1f, 0.82f, 0.35f, 1f);

    [Header("타자 효과")]
    [Tooltip("1초에 나오는 글자 수")]
    [SerializeField, Min(1f)] private float charactersPerSecond = 25f;
    [Tooltip("Typing_Keys.wav (키 소리 여러 개가 0.16초 간격으로 들어 있음)")]
    [SerializeField] private AudioClip typingSound;
    [SerializeField, Range(0f, 1f)] private float typingVolume = 0.8f;

    [Tooltip("대사를 연타하다가 안내까지 넘겨버리는 것 방지 (초)")]
    [SerializeField] private float clickDelay = 0.4f;

    private RectTransform panelRect;
    private Image[] dims;           // 어두운 막 네 장 (위, 아래, 왼쪽, 오른쪽)
    private Image[] cornerLines;    // 대상 둘레 꺾쇠 (모서리 4개 x 선 2개)
    private RectTransform labelRoot;
    private TMP_Text labelText;
    private RawImage labelArrow;
    private RectTransform box;
    private CanvasGroup panelGroup;
    private Image frame;
    private RectTransform stripRoot;
    private RectTransform[] strips;
    private RectTransform[] stripFrames;
    private RawImage arrow;
    private Sprite frameSprite;
    private Texture2D arrowTexture;
    private AudioClip[] keySounds;
    private AudioSource audioSource;

    private bool isReady;
    private bool clicked;
    private bool enterPressed;
    private bool inventoryPressed;
    private bool spacePressed;
    private Vector2 clickPosition;
    private float boxHeight;

    // 지금 비추고 있는 대상
    private TutorialGuide guide;
    private RectTransform target;
    private float guideTime;
    private bool isGuideVisible;
    private bool isHovering;

    // 튜토리얼이 연 단서 선택창이나 인벤토리, 그리고 연 장의 번호
    private RefutationManager evidenceOwner;
    private NoteInventoryUI inventoryOwner;
    private int openedPage = -1;

    private float openedTime;
    private float nextSoundTime;
    private int closedFrame = -1;

    // 안내가 떠 있는 동안 + 닫힌 프레임까지 다른 입력을 막는다
    public static bool IsBlocking =>
        Instance != null &&
        Instance.panel != null &&
        (Instance.panel.activeSelf || Time.frameCount <= Instance.closedFrame);

    private void Awake()
    {
        Instance = this;

        if (panel == null || bodyText == null || pageText == null || bodyText == pageText)
        {
            Debug.LogError("[TutorialUI] Panel, Body Text, Page Text를 서로 다른 오브젝트로 연결해 주세요.", this);
            if (panel != null) panel.SetActive(false);
            return;
        }

        BuildLayout();
        BuildAudio();
        panel.SetActive(false);
        isReady = true;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (frameSprite != null) Destroy(frameSprite);
        if (arrowTexture != null) Destroy(arrowTexture);
        if (keySounds != null)
            foreach (AudioClip clip in keySounds) Destroy(clip);
    }

    // 아직 안 본 안내가 있는지
    public bool CanShow =>
        isReady && pages != null && pages.Length > 0 && PlayerPrefs.GetInt(Key(type), 0) == 0;

    // 아직 본 적 없을 때만 띄운다
    public void TryShow()
    {
        if (PlayerPrefs.GetInt(Key(type), 0) == 1) return;
        Open();
    }

    // Play 중에 컴포넌트 이름을 우클릭하면 바로 띄워볼 수 있다
    [ContextMenu("미리보기 (Play 중에만)")]
    private void Preview()
    {
        if (Application.isPlaying) Open();
    }

    private void Open()
    {
        if (!isReady || panel.activeSelf) return;
        if (pages == null || pages.Length == 0) return;

        panel.SetActive(true);
        openedTime = Time.unscaledTime;
        StartCoroutine(PlayRoutine());
    }

    private void Update()
    {
        if (!isReady || !panel.activeSelf) return;

        // 글자가 나오는 중에 키를 누르면 클릭처럼 한 번에 다 보여준다
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            enterPressed = true;
            if (guide != null && guide.openEvidence) clicked = true;
        }

        if (Input.GetKeyDown(KeyCode.I))
        {
            inventoryPressed = true;
            if (guide != null && guide.openInventory) clicked = true;
        }

        // Space로도 안내를 넘길 수 있다.
        // 대상을 직접 눌러야 하는 장은 대화 안내에서만 Space를 받는다 (대사를 넘기는 방법과 똑같이)
        if (Input.GetKeyDown(KeyCode.Space) && Time.unscaledTime - openedTime >= clickDelay)
        {
            if (type == TutorialType.Dialogue) spacePressed = true;
            else if (target != null && (guide.mustClick || guide.doubleClickSlot || guide.openInventory)) clickPosition = new Vector2(-10000f, -10000f);
            clicked = true;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!isReady || !panel.activeSelf) return;
        if (Time.unscaledTime - openedTime < clickDelay) return;

        clicked = true;
        clickPosition = eventData.position;
    }

    // ───────────── 진행 ─────────────

    private IEnumerator PlayRoutine()
    {
        FitBoxHeight();
        ClearTexts();
        PrepareGuide(0);

        yield return OpenBox();
        bool isPrepared = true;     // 창이 막 열려서 이 장의 준비가 끝난 상태

        for (int i = 0; i < pages.Length; i++)
        {
            if (!isPrepared)
            {
                bodyText.text = string.Empty;
                PrepareGuide(i);
                yield return Glitch(0.1f, 26f, 26f);
            }

            isPrepared = false;
            pageText.text = $"{i + 1} / {pages.Length}";
            isGuideVisible = target != null || (guide != null && guide.openInventory);

            yield return TypePage(Highlight(pages[i]));

            if (guide != null && guide.openEvidence)
            {
                yield return WaitForEnter();
                OpenEvidence(i);
                continue;
            }

            if (guide != null && guide.openInventory)
            {
                yield return WaitForInventoryInput();
                yield return OpenInventory(i);
                continue;
            }

            if (target == null || !(guide.mustClick || guide.doubleClickSlot))
            {
                yield return WaitForClick();
                continue;
            }

            if (guide.doubleClickSlot)
            {
                yield return WaitForDoubleClick();
            }
            else
            {
                yield return WaitForTargetClick();
                PressTarget();
            }

            // 단서를 눌러 팝업이나 대사가 떴으면, 다 끝난 뒤에 안내를 이어간다
            if (IsGameBusy())
            {
                HideGuide();
                ClearTexts();
                panel.SetActive(false);
                yield return new WaitWhile(IsGameBusy);

                if (i + 1 >= pages.Length) break;

                panel.SetActive(true);
                openedTime = Time.unscaledTime;
                PrepareGuide(i + 1);
                yield return OpenBox();
                isPrepared = true;
            }
        }

        HideGuide();
        if (openedPage < pages.Length - 1) CloseOpened();
        if (panel.activeSelf) yield return CloseBox();

        closedFrame = Time.frameCount;
        panel.SetActive(false);
        PlayerPrefs.SetInt(Key(type), 1);
        PlayerPrefs.Save();
    }

    private IEnumerator TypePage(string text)
    {
        clicked = false;

        bodyText.text = text;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();

        // 색 태그를 뺀, 실제로 보이는 글자만 센다
        int total = bodyText.textInfo.characterCount;
        char[] characters = new char[total];
        for (int i = 0; i < total; i++)
            characters[i] = (char)bodyText.textInfo.characterInfo[i].character;

        int visible = 0;
        float budget = 0f;

        while (visible < total && !clicked)
        {
            budget += Time.unscaledDeltaTime;

            while (visible < total)
            {
                float cost = 1f / charactersPerSecond + PauseBefore(characters, visible);
                if (budget < cost) break;

                budget -= cost;
                if (char.IsLetterOrDigit(characters[visible])) PlayTypingSound();
                visible++;
            }

            bodyText.maxVisibleCharacters = visible;
            yield return null;
        }

        bodyText.maxVisibleCharacters = total;
    }

    // 문장부호 뒤에서 잠깐 쉰다
    private static float PauseBefore(char[] characters, int index)
    {
        if (index == 0) return 0f;

        char previous = characters[index - 1];
        char current = characters[index];

        if (previous == ',') return 0.14f;
        if (previous == '.' || previous == '…') return current == '.' || current == '…' ? 0.12f : 0.3f;
        if (previous == '?' || previous == '!') return current == '?' || current == '!' ? 0f : 0.3f;
        return 0f;
    }

    private IEnumerator WaitForClick()
    {
        clicked = false;
        arrow.gameObject.SetActive(true);
        Vector2 home = ArrowHome;
        float time = 0f;

        while (!clicked)
        {
            time += Time.unscaledDeltaTime;
            float wave = Mathf.Sin(time * 6f);
            arrow.rectTransform.anchoredPosition = home + new Vector2(0f, wave * 4f);
            arrow.color = WithAlpha(accentColor, 0.75f + 0.25f * wave);
            yield return null;
        }

        arrow.gameObject.SetActive(false);
    }

    private void ClearTexts()
    {
        bodyText.text = string.Empty;
        pageText.text = string.Empty;
        arrow.gameObject.SetActive(false);
    }

    // ───────────── 여기를 클릭 ─────────────

    // 이 장에서 비출 대상을 찾고, 창이 대상을 가리면 창을 비켜준다
    private void PrepareGuide(int index)
    {
        HideGuide();
        if (index > openedPage + 1) CloseOpened();

        guide = guides == null ? null : Array.Find(guides, g => g != null && g.page == index + 1);

        if (guide != null)
        {
            bool hasName = !string.IsNullOrWhiteSpace(guide.targetName);
            GameObject found = hasName ? GameObject.Find(guide.targetName) : null;

            if (guide.doubleClickSlot) target = FindFirstSlot();
            else target = found != null ? found.transform as RectTransform : null;

            if (target == null && (hasName || guide.doubleClickSlot))
                Debug.LogWarning($"[TutorialUI] {guide.page}장에서 비출 대상({guide.targetName})을 찾지 못해 안내만 표시합니다.", this);
        }

        PlaceBox();
    }

    private void HideGuide()
    {
        SetHover(false);
        isGuideVisible = false;
        guideTime = 0f;
        guide = null;
        target = null;

        ClearHole();
        labelRoot.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!isReady || !isGuideVisible || !panel.activeSelf) return;

        guideTime += Time.unscaledDeltaTime;

        // 비출 곳 없이 I 키만 기다리는 장: 창 아래에 문구를 띄운다
        if (target == null && guide != null && guide.openInventory)
        {
            ShowLabelUnderBox();
            return;
        }

        // 비추던 대상이 사라지면 평범한 안내로 바꾼다 (키를 기다리는 장은 계속 기다린다)
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            TutorialGuide current = guide;
            HideGuide();
            if (current != null && (current.openEvidence || current.openInventory)) guide = current;
            return;
        }

        // 넓은 빛이 대상으로 모여든 다음, 테두리가 숨 쉬듯 움직인다
        float t = Mathf.Clamp01(guideTime / 0.35f);
        float wide = 420f * (1f - t) * (1f - t) * (1f - t);
        Rect hole = Expand(GetTargetRect(), 10f);

        // 화면 끝에 붙은 대상도 테두리가 보이게 안쪽으로 조금 당긴다
        Rect inner = Expand(panelRect.rect, -14f);
        hole = Rect.MinMaxRect(
            Mathf.Max(hole.xMin, inner.xMin), Mathf.Max(hole.yMin, inner.yMin),
            Mathf.Min(hole.xMax, inner.xMax), Mathf.Min(hole.yMax, inner.yMax));

        float pulse = 5f + 5f * Mathf.Sin(guideTime * 6f);
        SetHole(Expand(hole, wide), pulse, t);

        UpdateLabel(hole, t);
        SetHover(guide.mustClick && hole.Contains(ToPanelPoint(Input.mousePosition)));
    }

    private void UpdateLabel(Rect hole, float t)
    {
        bool hasLabel = !string.IsNullOrWhiteSpace(guide.label);
        labelRoot.gameObject.SetActive(hasLabel && t >= 1f);
        if (!hasLabel) return;

        const float height = LabelHeight;
        const float gap = LabelGap;
        float width = ResizeLabel();

        Rect screen = panelRect.rect;
        bool below = IsLabelBelow(hole);

        float bob = Mathf.Sin(guideTime * 5f) * 5f;
        float y = below ? hole.yMin - gap - height * 0.5f - bob : hole.yMax + gap + height * 0.5f + bob;
        float x = Mathf.Clamp(hole.center.x, screen.xMin + width * 0.5f + 16f, screen.xMax - width * 0.5f - 16f);
        labelRoot.anchoredPosition = new Vector2(x, y) - screen.center;

        // 화살표는 항상 대상 쪽을 가리킨다
        labelArrow.enabled = true;
        labelArrow.rectTransform.anchoredPosition = new Vector2(hole.center.x - x, below ? height * 0.5f + 11f : -height * 0.5f - 11f);
        labelArrow.rectTransform.localScale = new Vector3(1f, below ? -1f : 1f, 1f);
    }

    // 문구를 넣고 글자 길이에 맞춰 칸 너비를 정한다
    private float ResizeLabel()
    {
        if (labelText.text != guide.label) labelText.text = guide.label;

        float width = labelText.GetPreferredValues(guide.label).x + 48f;
        labelRoot.sizeDelta = new Vector2(width, LabelHeight);
        return width;
    }

    private void ShowLabelUnderBox()
    {
        bool hasLabel = !string.IsNullOrWhiteSpace(guide.label);
        labelRoot.gameObject.SetActive(hasLabel);
        if (!hasLabel) return;

        ResizeLabel();
        labelArrow.enabled = false;

        Rect boxRect = GetBoxRect();
        float bob = Mathf.Sin(guideTime * 5f) * 5f;
        labelRoot.anchoredPosition =
            new Vector2(boxRect.center.x, boxRect.yMin - LabelGap - LabelHeight * 0.5f + bob) - panelRect.rect.center;
    }

    // 문구는 창과 겹치지 않는 쪽에 두되, 화면 밖으로 나가면 반대쪽으로 옮긴다
    private bool IsLabelBelow(Rect hole)
    {
        Rect screen = panelRect.rect;
        float space = LabelGap + LabelHeight + 10f;

        if (hole.center.y < GetBoxRect().center.y) return hole.yMin - space >= screen.yMin;
        return hole.yMax + space > screen.yMax;
    }

    private IEnumerator WaitForEnter()
    {
        enterPressed = false;
        while (!enterPressed) yield return null;
    }

    private void OpenEvidence(int index)
    {
        evidenceOwner = FindAnyObjectByType<RefutationManager>();
        if (evidenceOwner == null) return;

        evidenceOwner.OpenEvidenceSelection();
        openedPage = index;
    }

    // 비춘 노트를 클릭하거나 I 키를 누를 때까지 기다린다
    private IEnumerator WaitForInventoryInput()
    {
        inventoryPressed = false;
        clicked = false;

        while (!inventoryPressed)
        {
            if (clicked)
            {
                clicked = false;
                if (target != null && Expand(GetTargetRect(), 10f).Contains(ToPanelPoint(clickPosition)))
                {
                    PressTarget();
                    yield break;
                }
            }
            yield return null;
        }
    }

    private IEnumerator OpenInventory(int index)
    {
        HideGuide();
        ClearTexts();

        inventoryOwner = FindAnyObjectByType<NoteInventoryUI>();
        if (inventoryOwner == null) yield break;

        openedPage = index;
        if (!inventoryOwner.IsOpen) inventoryOwner.ToggleInventory();

        // 노트가 다 올라온 다음에 칸의 위치를 잰다
        yield return new WaitForSecondsRealtime(
            inventoryOwner.riseDuration + inventoryOwner.settleDuration + inventoryOwner.pageFadeTime + 0.1f);
    }

    private RectTransform FindFirstSlot()
    {
        if (inventoryOwner == null || inventoryOwner.slotContainer == null) return null;
        if (inventoryOwner.slotContainer.childCount == 0) return null;
        return inventoryOwner.slotContainer.GetChild(0) as RectTransform;
    }

    // 칸에 클릭을 그대로 전달하고, 더블클릭으로 단서 팝업이 뜰 때까지 기다린다
    private IEnumerator WaitForDoubleClick()
    {
        clicked = false;

        while (target != null)
        {
            if (clicked)
            {
                clicked = false;
                if (Expand(GetTargetRect(), 10f).Contains(ToPanelPoint(clickPosition)))
                {
                    PressTarget();
                    if (IsGameBusy()) yield break;
                }
            }
            yield return null;
        }

        yield return WaitForClick();
    }

    private void CloseOpened()
    {
        if (evidenceOwner != null) evidenceOwner.CloseEvidenceSelection();
        if (inventoryOwner != null && inventoryOwner.IsOpen) inventoryOwner.ToggleInventory();
        evidenceOwner = null;
        inventoryOwner = null;
        openedPage = -1;
    }

    private IEnumerator WaitForTargetClick()
    {
        clicked = false;
        spacePressed = false;

        while (target != null)
        {
            if (clicked)
            {
                clicked = false;
                if (spacePressed || Expand(GetTargetRect(), 10f).Contains(ToPanelPoint(clickPosition))) yield break;
            }
            yield return null;
        }

        // 기다리는 사이 대상이 사라졌으면 아무 데나 눌러도 넘어가게 한다
        yield return WaitForClick();
    }

    // 안내창이 클릭을 받았으므로, 뒤에 있는 진짜 버튼에 클릭을 전달한다
    private void PressTarget()
    {
        if (target == null) return;

        GameObject pressed = target.gameObject;
        SetHover(false);

        PointerEventData click = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            position = clickPosition
        };
        ExecuteEvents.ExecuteHierarchy(pressed, click, ExecuteEvents.pointerClickHandler);
    }

    // 마우스를 올렸을 때 커서가 바뀌는 것도 대상에 전달한다
    private void SetHover(bool hover)
    {
        if (isHovering == hover) return;
        isHovering = hover;
        if (target == null) return;

        PointerEventData pointer = new PointerEventData(EventSystem.current);
        if (hover) ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        else ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerExitHandler);
    }

    private static bool IsGameBusy()
    {
        return (ClueDetailPopup.Instance != null && ClueDetailPopup.Instance.IsBusy) ||
               (PointClickDialogueManager.Instance != null && PointClickDialogueManager.Instance.IsBusy);
    }

    // 대상이 차지하는 영역 (Panel 기준 좌표)
    private Rect GetTargetRect()
    {
        Rect local = target.rect;

        // 글자는 칸 크기보다 길게 나올 수 있어서 실제 글자 크기를 쓴다
        if (target.TryGetComponent(out TMP_Text text) && !string.IsNullOrEmpty(text.text))
        {
            Bounds bounds = text.textBounds;
            if (bounds.size.x > 1f) local = new Rect(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y);
        }

        List<Vector2> shape = new List<Vector2>
        {
            ToPanelLocal(local.xMin, local.yMin),
            ToPanelLocal(local.xMin, local.yMax),
            ToPanelLocal(local.xMax, local.yMax),
            ToPanelLocal(local.xMax, local.yMin)
        };

        // 화면 밖에 걸쳐 있거나 기울어진 대상은 화면에 보이는 부분만 비춘다
        Rect screen = panelRect.rect;
        List<Vector2> visible = Clip(shape, p => p.x - screen.xMin);
        visible = Clip(visible, p => screen.xMax - p.x);
        visible = Clip(visible, p => p.y - screen.yMin);
        visible = Clip(visible, p => screen.yMax - p.y);
        if (visible.Count > 0) shape = visible;

        Vector2 min = shape[0];
        Vector2 max = shape[0];
        foreach (Vector2 point in shape)
        {
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private Vector2 ToPanelLocal(float x, float y)
    {
        return panelRect.InverseTransformPoint(target.TransformPoint(new Vector3(x, y, 0f)));
    }

    // 다각형에서 distance가 0보다 작은 쪽을 잘라낸다
    private static List<Vector2> Clip(List<Vector2> shape, Func<Vector2, float> distance)
    {
        List<Vector2> result = new List<Vector2>();
        for (int i = 0; i < shape.Count; i++)
        {
            Vector2 a = shape[i];
            Vector2 b = shape[(i + 1) % shape.Count];
            float da = distance(a);
            float db = distance(b);

            if (da >= 0f) result.Add(a);
            if (da >= 0f != db >= 0f) result.Add(Vector2.Lerp(a, b, da / (da - db)));
        }
        return result;
    }

    private Vector2 ToPanelPoint(Vector2 screenPoint)
    {
        Canvas canvas = panelRect.GetComponentInParent<Canvas>().rootCanvas;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(panelRect, screenPoint, uiCamera, out Vector2 local);
        return local;
    }

    private static Rect Expand(Rect rect, float amount)
    {
        return Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount, rect.xMax + amount, rect.yMax + amount);
    }

    // ───────────── 창 연출 ─────────────

    private IEnumerator OpenBox()
    {
        StartCoroutine(FadePanel(0f, 1f, 0.12f));
        yield return Glitch(0.3f, 380f, 0f);
    }

    private IEnumerator CloseBox()
    {
        ClearTexts();
        StartCoroutine(FadePanel(1f, 0f, 0.2f));
        yield return Glitch(0.2f, 0f, 380f);
    }

    private IEnumerator FadePanel(float from, float to, float duration)
    {
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            panelGroup.alpha = Mathf.Lerp(from, to, time / duration);
            yield return null;
        }
        panelGroup.alpha = to;
    }

    // 창을 가로 조각으로 나눠 좌우로 어긋나게 한다 (조사창 아이템 패널이 열리는 연출과 같은 느낌)
    // startShift → endShift: 어긋나는 최대 거리. 0이면 제자리
    private IEnumerator Glitch(float duration, float startShift, float endShift)
    {
        const float frameTime = 0.05f;      // 뚝뚝 끊기게 보이도록 이 간격으로만 바꾼다
        float nextChange = 0f;

        frame.enabled = false;
        stripRoot.gameObject.SetActive(true);

        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            if (time >= nextChange)
            {
                nextChange = time + frameTime;
                float shift = Mathf.Lerp(startShift, endShift, time / duration);
                for (int i = 0; i < stripFrames.Length; i++)
                    strips[i].anchoredPosition = new Vector2(Random.Range(-shift, shift), 0f);
            }
            yield return null;
        }

        stripRoot.gameObject.SetActive(false);
        frame.enabled = true;
    }

    // ───────────── 배치 ─────────────

    private void BuildLayout()
    {
        Stretch(transform as RectTransform);
        panelRect = (RectTransform)panel.transform;
        Stretch(panelRect);

        // Panel의 Image는 투명하게 두고 클릭만 받는다. 어두운 배경은 따로 만든다
        if (!panel.TryGetComponent(out Image blocker)) blocker = panel.AddComponent<Image>();
        blocker.color = Color.clear;
        blocker.raycastTarget = true;

        if (!panel.TryGetComponent(out panelGroup)) panelGroup = panel.AddComponent<CanvasGroup>();

        BuildSpotlight();

        box = CreateRect("Box", panel.transform);

        BuildFrame();

        // 쪽 번호: 오른쪽 위
        SetupText(pageText, 24f, TextAlignmentOptions.TopRight, accentColor);
        Place(pageText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-Padding, -28f), new Vector2(200f, 32f));

        // 본문: 창 안쪽 전체
        SetupText(bodyText, fontSize, TextAlignmentOptions.Left, Color.white);
        RectTransform body = bodyText.rectTransform;
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.pivot = new Vector2(0.5f, 0.5f);
        body.offsetMin = new Vector2(Padding, FooterHeight);
        body.offsetMax = new Vector2(-Padding, -HeaderHeight);

        // 다음 화살표: 오른쪽 아래 (모서리 장식을 피해 조금 안쪽)
        arrowTexture = CreateArrowTexture(44, 28);
        arrow = CreateRect("NextArrow", box).gameObject.AddComponent<RawImage>();
        arrow.texture = arrowTexture;
        arrow.raycastTarget = false;
        Place(arrow.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f),
            ArrowHome, new Vector2(22f, 14f));

        BuildLabel();
    }

    private void BuildSpotlight()
    {
        dims = new Image[4];
        for (int i = 0; i < dims.Length; i++)
        {
            dims[i] = CreateRect("Dim" + i, panel.transform).gameObject.AddComponent<Image>();
            dims[i].color = new Color(0f, 0f, 0f, dimAlpha);
            dims[i].raycastTarget = false;
        }

        cornerLines = new Image[8];
        for (int i = 0; i < cornerLines.Length; i++)
        {
            cornerLines[i] = CreateRect("Corner" + i, panel.transform).gameObject.AddComponent<Image>();
            cornerLines[i].color = accentColor;
            cornerLines[i].raycastTarget = false;
        }

        ClearHole();
    }

    // 비출 곳이 없을 때: 막 한 장으로 화면 전체를 덮는다
    private void ClearHole()
    {
        Stretch(dims[0].rectTransform);
        for (int i = 1; i < dims.Length; i++) dims[i].gameObject.SetActive(false);
        foreach (Image line in cornerLines) line.gameObject.SetActive(false);
    }

    // 네모 칸만 남기고 둘레를 막 네 장으로 덮은 뒤, 칸의 모서리에 꺾쇠를 그린다
    private void SetHole(Rect hole, float edgeOffset, float edgeAlpha)
    {
        // 화면 가장자리에 틈이 보이지 않게 조금 넓게 덮는다
        Rect all = Expand(panelRect.rect, 50f);
        float left = Mathf.Clamp(hole.xMin, all.xMin, all.xMax);
        float right = Mathf.Clamp(hole.xMax, all.xMin, all.xMax);
        float bottom = Mathf.Clamp(hole.yMin, all.yMin, all.yMax);
        float top = Mathf.Clamp(hole.yMax, all.yMin, all.yMax);

        PlaceEdges(dims[0], all.xMin, top, all.xMax, all.yMax);
        PlaceEdges(dims[1], all.xMin, all.yMin, all.xMax, bottom);
        PlaceEdges(dims[2], all.xMin, bottom, left, top);
        PlaceEdges(dims[3], right, bottom, all.xMax, top);

        Rect edge = Expand(hole, edgeOffset);
        float length = Mathf.Min(34f, Mathf.Min(edge.width, edge.height) * 0.35f);
        const float thickness = 5f;

        for (int i = 0; i < 4; i++)
        {
            bool isRight = i % 2 == 1;
            bool isTop = i >= 2;
            float x = isRight ? edge.xMax : edge.xMin;
            float y = isTop ? edge.yMax : edge.yMin;
            float dx = isRight ? -1f : 1f;
            float dy = isTop ? -1f : 1f;

            PlaceEdges(cornerLines[i * 2], x, y, x + dx * length, y + dy * thickness);
            PlaceEdges(cornerLines[i * 2 + 1], x, y + dy * thickness, x + dx * thickness, y + dy * length);
        }

        foreach (Image line in cornerLines) line.color = WithAlpha(accentColor, edgeAlpha);
    }

    private static void PlaceEdges(Image image, float xA, float yA, float xB, float yB)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        image.gameObject.SetActive(true);
        Place(image.rectTransform, center, center, center,
            new Vector2((xA + xB) * 0.5f, (yA + yB) * 0.5f),
            new Vector2(Mathf.Abs(xB - xA), Mathf.Abs(yB - yA)));
    }

    private void BuildLabel()
    {
        Vector2 center = new Vector2(0.5f, 0.5f);

        labelRoot = CreateRect("GuideLabel", panel.transform);
        Place(labelRoot, center, center, center, Vector2.zero, Vector2.zero);

        Image background = labelRoot.gameObject.AddComponent<Image>();
        background.color = accentColor;
        background.raycastTarget = false;

        // 쪽 번호 텍스트를 복사해서 같은 한글 폰트를 쓴다
        labelText = Instantiate(pageText, labelRoot);
        labelText.name = "Text";
        labelText.fontSize = 28f;
        labelText.alignment = TextAlignmentOptions.Center;
        labelText.textWrappingMode = TextWrappingModes.NoWrap;
        labelText.color = new Color(0.04f, 0.1f, 0.07f, 1f);
        Stretch(labelText.rectTransform);

        labelArrow = CreateRect("Arrow", labelRoot).gameObject.AddComponent<RawImage>();
        labelArrow.texture = arrowTexture;
        labelArrow.color = accentColor;
        labelArrow.raycastTarget = false;
        Place(labelArrow.rectTransform, center, center, center, Vector2.zero, new Vector2(28f, 18f));

        labelRoot.gameObject.SetActive(false);
    }

    private void BuildFrame()
    {
        if (frameTexture != null)
        {
            float width = frameTexture.width;
            float height = frameTexture.height;
            Vector4 border = new Vector4(width * FrameLeft, 0f, width * FrameRight, 0f);
            frameSprite = Sprite.Create(frameTexture, new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
        else
        {
            Debug.LogWarning("[TutorialUI] Frame Texture가 비어 있어 단색 창으로 표시합니다.", this);
        }

        frame = CreateFrameImage("Frame", box);
        Stretch(frame.rectTransform);

        stripRoot = CreateRect("GlitchStrips", box);
        Stretch(stripRoot);

        int count = StripEdges.Length - 1;
        strips = new RectTransform[count];
        stripFrames = new RectTransform[count];
        for (int i = 0; i < count; i++)
        {
            // 창의 일부 높이만 보이는 마스크 + 그 안에 창 전체 그림
            strips[i] = CreateRect("Strip" + i, stripRoot);
            strips[i].gameObject.AddComponent<RectMask2D>();
            Place(strips[i], new Vector2(0f, StripEdges[i]), new Vector2(1f, StripEdges[i + 1]),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            stripFrames[i] = CreateFrameImage("Frame", strips[i]).rectTransform;
        }

        stripRoot.gameObject.SetActive(false);
    }

    private Image CreateFrameImage(string objectName, Transform parent)
    {
        Image image = CreateRect(objectName, parent).gameObject.AddComponent<Image>();
        image.raycastTarget = false;

        if (frameSprite == null)
        {
            image.color = new Color(0.04f, 0.09f, 0.06f, 0.94f);
            return image;
        }

        image.sprite = frameSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = frameTexture.height / FrameHeight;
        return image;
    }

    private static Vector2 ArrowHome => new Vector2(-104f, 40f);

    // 가장 긴 문구에 맞춰 창 높이를 정한다
    private void FitBoxHeight()
    {
        float textHeight = 0f;
        foreach (string page in pages)
        {
            Vector2 size = bodyText.GetPreferredValues(Highlight(page), boxWidth - Padding * 2f, Mathf.Infinity);
            textHeight = Mathf.Max(textHeight, size.y);
        }

        boxHeight = Mathf.Max(FrameHeight, HeaderHeight + textHeight + FooterHeight);

        Vector2 bottomCenter = new Vector2(0.5f, 0f);
        for (int i = 0; i < stripFrames.Length; i++)
        {
            Place(stripFrames[i], bottomCenter, bottomCenter, bottomCenter,
                new Vector2(0f, -StripEdges[i] * boxHeight), new Vector2(boxWidth, boxHeight));
        }
    }

    // 평소에는 Box Bottom 위치에, 비출 대상을 가리게 되면 화면 위나 아래로 옮긴다
    private void PlaceBox()
    {
        MoveBox(boxBottom);
        if (target == null) return;

        Rect targetRect = Expand(GetTargetRect(), 20f);

        // 옆에 뜨는 문구 자리까지 비워둔다
        if (!string.IsNullOrWhiteSpace(guide.label))
        {
            float space = LabelGap + LabelHeight + 10f;
            if (IsLabelBelow(targetRect)) targetRect.yMin -= space;
            else targetRect.yMax += space;
        }

        if (!GetBoxRect().Overlaps(targetRect)) return;

        bool targetIsHigh = targetRect.center.y > panelRect.rect.center.y;
        MoveBox(targetIsHigh ? 50f : panelRect.rect.height - boxHeight - 50f);
    }

    private void MoveBox(float bottom)
    {
        Vector2 bottomCenter = new Vector2(0.5f, 0f);
        Place(box, bottomCenter, bottomCenter, bottomCenter, new Vector2(0f, bottom), new Vector2(boxWidth, boxHeight));
    }

    private Rect GetBoxRect()
    {
        Rect screen = panelRect.rect;
        return new Rect(screen.center.x - boxWidth * 0.5f, screen.yMin + box.anchoredPosition.y, boxWidth, boxHeight);
    }

    private void SetupText(TMP_Text text, float size, TextAlignmentOptions alignment, Color color)
    {
        text.transform.SetParent(box, false);
        text.transform.localScale = Vector3.one;
        text.transform.localRotation = Quaternion.identity;
        text.gameObject.SetActive(true);
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.margin = Vector4.zero;
        text.lineSpacing = 8f;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
    }

    private RectTransform CreateRect(string objectName, Transform parent)
    {
        GameObject created = new GameObject(objectName, typeof(RectTransform));
        created.layer = panel.layer;
        created.transform.SetParent(parent, false);
        return (RectTransform)created.transform;
    }

    private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static void Stretch(RectTransform rect)
    {
        if (rect == null) return;
        rect.localScale = Vector3.one;
        Place(rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    // ───────────── 그림 / 소리 ─────────────

    // 폰트에 ▼ 글자가 없어도 깨지지 않게 그림으로 만든다
    private static Texture2D CreateArrowTexture(int width, int height)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            float halfWidth = (y + 0.5f) / height * width * 0.5f;
            for (int x = 0; x < width; x++)
            {
                float alpha = Mathf.Clamp01(halfWidth - Mathf.Abs(x + 0.5f - width * 0.5f) + 0.5f);
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private void BuildAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        if (typingSound == null)
        {
            Debug.LogWarning("[TutorialUI] Typing Sound가 비어 있어 타자 소리가 나지 않습니다.", this);
            return;
        }

        // 한 파일에 이어 붙인 키 소리를 하나씩 잘라 둔다
        const float keyLength = 0.16f;
        int keySamples = Mathf.RoundToInt(keyLength * typingSound.frequency);
        int count = Mathf.Max(1, typingSound.samples / keySamples);

        AudioClip[] sliced = new AudioClip[count];
        for (int i = 0; i < count; i++)
        {
            float[] samples = new float[keySamples * typingSound.channels];
            if (!typingSound.GetData(samples, i * keySamples))
            {
                Debug.LogWarning("[TutorialUI] Typing Sound의 Load Type을 Decompress On Load로 바꿔 주세요.", this);
                return;
            }

            sliced[i] = AudioClip.Create("TutorialKey" + i, keySamples, typingSound.channels, typingSound.frequency, false);
            sliced[i].SetData(samples, 0);
        }
        keySounds = sliced;
    }

    private void PlayTypingSound()
    {
        if (keySounds == null || Time.unscaledTime < nextSoundTime) return;

        // 사람이 치는 것처럼 간격과 세기를 조금씩 다르게 한다
        nextSoundTime = Time.unscaledTime + Random.Range(0.075f, 0.15f);

        // 설정창의 효과음 크기를 따라간다
        float volume = typingVolume * PlayerPrefs.GetFloat("SFXVolume", 0.4f) * Random.Range(0.7f, 1f);
        audioSource.pitch = Random.Range(0.96f, 1.04f);
        audioSource.PlayOneShot(keySounds[Random.Range(0, keySounds.Length)], volume);
    }

    // ───────────── 기타 ─────────────

    // [I], [Enter]처럼 대괄호로 감싼 부분에 색을 입힌다
    private string Highlight(string text)
    {
        string color = ColorUtility.ToHtmlStringRGB(highlightColor);
        return Regex.Replace(text ?? string.Empty, @"\[(.+?)\]", $"<color=#{color}>[$1]</color>");
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    // 새 게임을 시작할 때 다시 볼 수 있게 초기화
    public static void ResetSeen()
    {
        PlayerPrefs.DeleteKey(Key(TutorialType.Investigation));
        PlayerPrefs.DeleteKey(Key(TutorialType.Refutation));
        PlayerPrefs.DeleteKey(Key(TutorialType.Dialogue));
    }

    private static string Key(TutorialType t) => $"TutorialSeen_{t}";
}