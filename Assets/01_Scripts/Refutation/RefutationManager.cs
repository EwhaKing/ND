using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class RefutationManager : MonoBehaviour
{
    [Header("UI 그룹 (부모 오브젝트)")]
    [SerializeField] private GameObject generalDialogueGroup;  // GeneralDialogueGroup
    [SerializeField] private GameObject refutationUIGroup;       // RefutationUIGroup

    [Header("매니저")]
    [SerializeField] private ChatDialogueManager generalDialogueManager;   // DialougeManager_1
    [SerializeField] private ChatDialogueManager testimonyDialogueManager;  // DialougeManager_2
    [SerializeField] private RefutationDatabase refutationDatabase;

    [Header("논파 관련")]
    [SerializeField] private List<string> testimonyIdList;
    [SerializeField] private int playerLife = 5;
    [SerializeField] private float successCutinDuration = 3.5f; // 논파 성공 컷인 지속 시간 (초)

    private Coroutine successCutinCoroutine;

    [Header("논파 내부 UI 세부요소")]
    [SerializeField] private GameObject refutationArrowsUI;
    [SerializeField] private GameObject leftArrowBtn;
    [SerializeField] private GameObject rightArrowBtn;
    [SerializeField] private GameObject successPopupUI;
    [SerializeField] private TextMeshProUGUI lifeText;

        [Header("정답 연출")]
    [SerializeField] private CanvasGroup successCanvasGroup;   // FinishText에 CanvasGroup 추가 후 연결
    [SerializeField] private Image successFlash;                // 화면 전체를 덮는 흰색 Image (처음엔 꺼 둠)
    [SerializeField] private RectTransform shakeTarget;         // 흔들 대상 (선택, 비워도 됨)
    
    [Header("인벤토리")]
    [SerializeField] private GameObject evidenceSelectionPanel;
    [SerializeField] private GameObject evidenceSlotPrefab;
    [SerializeField] private Transform evidenceContentParent;

    [Header("Standing")]
    [SerializeField] private StandingController standingController;

    [Header("Default Responses")]
    [SerializeField] private string defaultWrongMessage = "이건 모순과 관련 없는 것 같아.";

    private int currentIndex = 0;
    private string lockedTestimonyId;
    private bool isSelectingEvidence = false;
    private bool isShowingWrongDialogue = false;
    private bool isRefutationFinished = false;

    private Action onSuccessCallback;
    private Action onFailCallback;

    // 정답 경로별 대사 그룹 ID (증언ID_단서ID)
    public string SuccessDialogueId { get; private set; }

    // 최초 목숨 수 (재도전 시 이 값으로 되돌림). -1 = 아직 기록 전
    private int initialLife = -1;

    private void Awake()
    {
        if (evidenceSelectionPanel != null) evidenceSelectionPanel.SetActive(false);
        if (successPopupUI != null) successPopupUI.SetActive(false);
    }

    private void Update()
    {
        // 오답 대사 중에는 ChatDialogueManager만 입력을 처리
        if (isRefutationFinished || isShowingWrongDialogue) return;
        if (TutorialUI.IsBlocking) return;

        if (!isSelectingEvidence)
        {
            // 클릭/Space: 증언 타이핑만 즉시 완료 (창은 닫지 않음)
            if (testimonyDialogueManager != null && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space)))
            {
                testimonyDialogueManager.ForceCompleteTyping();
            }

            if (Input.GetKeyDown(KeyCode.LeftArrow)) OnClickPrev();
            if (Input.GetKeyDown(KeyCode.RightArrow)) OnClickNext();

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                OpenEvidenceSelection();
            }
        }
        else
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseEvidenceSelection();
            }
        }
    }

    public void InitializeDatabase(RefutationData stageData)
    {
        if (refutationDatabase != null && stageData != null)
        {
            refutationDatabase.Initialize(stageData.refutationCsv, stageData.customWrongCsv);
        }
    }

    public void StartRefutation(List<string> testimonies, Action onSuccess, Action onFail)
    {
        this.testimonyIdList = testimonies;
        this.onSuccessCallback = onSuccess;
        this.onFailCallback = onFail;

        // 재도전 시 목숨 초기화 (비활성 오브젝트면 Awake 전일 수 있어서 여기서 기록)
        if (initialLife < 0) initialLife = playerLife;
        playerLife = initialLife;

        gameObject.SetActive(true);
        StartTestimony();
    }

    public void StartTestimony()
    {
        if (testimonyIdList == null || testimonyIdList.Count == 0) return;

        currentIndex = 0;
        isSelectingEvidence = false;
        isShowingWrongDialogue = false;
        isRefutationFinished = false;

        // UI 초기 상태 리셋
        if (refutationUIGroup != null) refutationUIGroup.SetActive(true);
        if (generalDialogueGroup != null) generalDialogueGroup.SetActive(false);

        if (refutationArrowsUI != null) refutationArrowsUI.SetActive(true);
        if (successPopupUI != null) successPopupUI.SetActive(false);
        
        // 증거 선택 창(CluePanel)을 명시적으로 숨김
        if (evidenceSelectionPanel != null) evidenceSelectionPanel.SetActive(false);

        UpdateLifeUI();

        ShowCurrentLine();
    }

    private void ShowCurrentLine()
    {
        if (refutationDatabase == null) return;

        string currentTestimonyId = testimonyIdList[currentIndex];
        var entry = refutationDatabase.GetRefutationData(currentTestimonyId);

        if (entry != null)
        {
            if (testimonyDialogueManager != null)
            {
                testimonyDialogueManager.ShowDialogueUI();
                testimonyDialogueManager.ShowSingleLine(entry.character, entry.dialogue, null);
            }

            if (standingController != null)
            {
                if (!string.IsNullOrWhiteSpace(entry.expression))
                {
                    standingController.SetExpression(entry.expression);
                }
                
                // character(표시용 이름) 대신 standName(스탠딩 고유 식별자) 전달
                string targetStand = !string.IsNullOrWhiteSpace(entry.standName) ? entry.standName : entry.character;
                standingController.SetColor(targetStand);
            }
        }

        if (leftArrowBtn != null) leftArrowBtn.SetActive(currentIndex > 0);
        if (rightArrowBtn != null) rightArrowBtn.SetActive(currentIndex < testimonyIdList.Count - 1);
    }

    private void HandleWrongEvidence(string selectedEvidenceId)
    {
        playerLife--;
        UpdateLifeUI();
        SFXPlayer.Instance?.PlayWrong();

        if (playerLife <= 0)
        {
            FailRefutation();
            return;
        }

        isSelectingEvidence = false;

        // 2. 오답 연출 시: 논파 UI 그룹을 끄고, 일반 대화 UI 그룹을 켬
        if (refutationUIGroup != null) refutationUIGroup.SetActive(false);
        if (generalDialogueGroup != null) generalDialogueGroup.SetActive(true);

        var customWrongDialogue = refutationDatabase.GetCustomWrongDialogue(lockedTestimonyId, selectedEvidenceId);

        List<ChatDialogueManager.DialogueLine> lines = new();

        if (customWrongDialogue != null)
        {
            foreach (var item in customWrongDialogue)
            {
                lines.Add(new ChatDialogueManager.DialogueLine
                {
                    speaker = item.speaker,
                    dialogue = item.wrongMessage
                });
            }
        }

        // 커스텀 대사가 없으면 기본 오답 대사 사용
        if (lines.Count == 0)
        {
            lines.Add(new ChatDialogueManager.DialogueLine
            {
                speaker = string.Empty,
                dialogue = defaultWrongMessage
            });
        }

        if (generalDialogueManager == null)
        {
            ReturnToTestimony();
            return;
        }

        isShowingWrongDialogue = true;
        generalDialogueManager.ShowDialogueUI();
        generalDialogueManager.StartDialogue(lines.ToArray(), ReturnToTestimony);
    }

    private void ReturnToTestimony()
    {
        isShowingWrongDialogue = false;
        isSelectingEvidence = false;

        // 3. 증언으로 복귀 시: 일반 대화 UI 그룹을 끄고, 논파 UI 그룹을 켬
        if (generalDialogueGroup != null) generalDialogueGroup.SetActive(false);
        if (refutationUIGroup != null) refutationUIGroup.SetActive(true);

        if (refutationArrowsUI != null) refutationArrowsUI.SetActive(true);
        ShowCurrentLine();
    }

    private void UpdateLifeUI()
    {
        if (lifeText != null) lifeText.text = $"남은 목숨: {playerLife}";
    }

    public void OnClickPrev()
    {
        if (isSelectingEvidence || isShowingWrongDialogue || currentIndex <= 0) return;
        currentIndex--;
        ShowCurrentLine();
    }

    public void OnClickNext()
    {
        if (isSelectingEvidence || isShowingWrongDialogue || currentIndex >= testimonyIdList.Count - 1) return;
        currentIndex++;
        ShowCurrentLine();
    }

    public void OpenEvidenceSelection()
    {
        if (testimonyIdList == null || testimonyIdList.Count == 0) return;

        lockedTestimonyId = testimonyIdList[currentIndex];
        isSelectingEvidence = true;

        if (refutationArrowsUI != null) refutationArrowsUI.SetActive(false);
        if (evidenceSelectionPanel != null) evidenceSelectionPanel.SetActive(true);

        RefreshEvidenceUI();
    }

    private void RefreshEvidenceUI()
    {
        if (evidenceSlotPrefab == null || evidenceContentParent == null) return;

        foreach (Transform child in evidenceContentParent) Destroy(child.gameObject);

        IReadOnlyList<ClueData> clues = null;
        if (GameProgressManager.Instance != null) clues = GameProgressManager.Instance.AcquiredClues;
        if ((clues == null || clues.Count == 0) && InventoryManager.Instance != null) clues = InventoryManager.Instance.acquiredItems;

        if (clues == null || clues.Count == 0) return;

        foreach (ClueData clue in clues)
        {
            if (clue == null) continue;

            GameObject newSlotObj = Instantiate(evidenceSlotPrefab, evidenceContentParent);
            Button slotBtn = newSlotObj.GetComponent<Button>();

            if (slotBtn != null)
            {
                string capturedClueID = clue.clueID;
                slotBtn.onClick.AddListener(() => OnSelectEvidence(capturedClueID));
            }

            Transform iconTransform = newSlotObj.transform.Find("ClueIcon");
            if (iconTransform != null && clue.clueIcon != null)
            {
                Image iconImage = iconTransform.GetComponent<Image>();
                if (iconImage != null) { iconImage.sprite = clue.clueIcon; iconImage.preserveAspect = true; }
            }
        }
    }

    public void OnSelectEvidence(string selectedEvidenceId)
    {
        if (!isSelectingEvidence || isRefutationFinished || refutationDatabase == null) return;

        var entry = refutationDatabase.GetRefutationData(lockedTestimonyId);
        if (entry == null) return;

        if (evidenceSelectionPanel != null) evidenceSelectionPanel.SetActive(false);

        if (entry.isWeakPoint && IsCorrectEvidence(entry.correctEvidenceId, selectedEvidenceId))
        {
            SuccessDialogueId = $"{lockedTestimonyId}_{selectedEvidenceId}";
            HandleCorrectEvidence();
        }
        else
        {
            HandleWrongEvidence(selectedEvidenceId);
        }
    }

    // correctEvidenceId에 '|'로 구분해 적은 단서 중 하나면 정답
    private bool IsCorrectEvidence(string correctEvidenceIds, string selectedEvidenceId)
    {
        foreach (string id in correctEvidenceIds.Split('|'))
        {
            if (id.Trim() == selectedEvidenceId) return true;
        }
        return false;
    }

    private void HandleCorrectEvidence()
    {
        isSelectingEvidence = false;
        isShowingWrongDialogue = false;
        isRefutationFinished = true; // Update() 내의 마우스/키보드 입력을 완전히 차단

        // 단서 창 및 논파 UI 요소 숨김
        if (evidenceSelectionPanel != null) evidenceSelectionPanel.SetActive(false);
        if (refutationArrowsUI != null) refutationArrowsUI.SetActive(false);

        // 연출 코루틴 시작
        if (successCutinCoroutine != null) StopCoroutine(successCutinCoroutine);
        successCutinCoroutine = StartCoroutine(CoSuccessCutinRoutine());
    }

    private System.Collections.IEnumerator CoSuccessCutinRoutine()
    {
        SFXPlayer.Instance?.PlayRefute();

        RectTransform popupRect = successPopupUI != null ? successPopupUI.GetComponent<RectTransform>() : null;
        Vector2 basePos = shakeTarget != null ? shakeTarget.anchoredPosition : Vector2.zero;

        if (successFlash != null) successFlash.gameObject.SetActive(true);
        if (successPopupUI != null) successPopupUI.SetActive(true);

        // "논파!" 스탬프: 크게 → 원래 크기로 쾅, 흰 플래시는 사라지고 화면은 잠깐 흔들림
        float t = 0f, dur = 0.25f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float ease = 1f - Mathf.Pow(1f - k, 3f);

            if (popupRect != null) popupRect.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, ease);
            if (successCanvasGroup != null) successCanvasGroup.alpha = k;
            if (successFlash != null) successFlash.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.8f, 0f, k));
            if (shakeTarget != null) shakeTarget.anchoredPosition = basePos + UnityEngine.Random.insideUnitCircle * 14f * (1f - k);

            yield return null;
        }

        if (popupRect != null) popupRect.localScale = Vector3.one;
        if (shakeTarget != null) shakeTarget.anchoredPosition = basePos;
        if (successFlash != null) successFlash.gameObject.SetActive(false);

        // 잠깐 보여준 뒤 다음 대사로
        yield return new WaitForSeconds(0.9f);
        ConfirmSuccess();
    }

    public void ConfirmSuccess()
    {
        if (successPopupUI != null) successPopupUI.SetActive(false);
        if (refutationUIGroup != null) refutationUIGroup.SetActive(false);
        gameObject.SetActive(false);

        onSuccessCallback?.Invoke();
    }

    private void FailRefutation()
    {
        isSelectingEvidence = false;
        isShowingWrongDialogue = false;
        isRefutationFinished = true;

        if (generalDialogueGroup != null) generalDialogueGroup.SetActive(false);
        if (refutationUIGroup != null) refutationUIGroup.SetActive(false);
        gameObject.SetActive(false);

        onFailCallback?.Invoke();
    }

    public void CloseEvidenceSelection()
    {
        if (evidenceSelectionPanel != null) evidenceSelectionPanel.SetActive(false);
        if (refutationArrowsUI != null) refutationArrowsUI.SetActive(true);

        isSelectingEvidence = false;
        isShowingWrongDialogue = false;
    }
}