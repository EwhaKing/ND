using UnityEngine.EventSystems;
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ChatDialogueManager
///
/// 담당:
/// - 대화창 UI의 화자 이름, 대사 텍스트, 다음 표시 아이콘을 제어
/// - DialogueLine 배열을 받아 순서대로 대사를 출력
/// - 모든 대사가 끝나면 대화창을 비활성화하고 완료 콜백을 호출.
///
/// 사용 위치:
/// - 대화창 UI 오브젝트에 부착
/// - 일반 대화, 조사 중 짧은 대화, 선택지 이후 반응 대사 등에 공통으로 사용
///
/// 연결:
/// - ScenarioRunner에서 대화 Step을 실행할 때 호출될 수 있음
/// - DialogueDatabase에서 가져온 speaker/dialogue 데이터를 출력하는 역할로 확장 가능
/// - StandingController, ChoiceController와 함께 비주얼 노벨식 대화 연출 구성
///
/// TODO:
/// - Narration 타입일 때, 지문만 출력하는 기능 추가
/// - CG 타입일 때 CG 이미지와 대화창을 함께 출력하는 기능 추가
/// - 대사 사이 Wait, Fade, Shake 등 연출 명령과의 연결 추가
/// 
/// </summary>
public class ChatDialogueManager : MonoBehaviour
{
    [Serializable]
    public class DialogueLine
    {
        public string speaker;

        [TextArea(2, 6)]
        public string dialogue;
    }

    [SerializeField] private GameObject dialogueRoot;

    [Header("UI")]
    [SerializeField] private GameObject nameBG;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private GameObject nextIndicator;
    [SerializeField] private Button clickArea;
    

    [Header("Typing")]
    [SerializeField, Min(0.001f)]
    private float typingSpeed = 0.04f;
    [SerializeField, Min(0f)]
    private float nextInputDelay = 0.3f;

    [Header("Log")]
    [SerializeField]
    private DialogueLogManager dialogueLogManager;

    private DialogueLine[] currentLines;

    private int currentLineIndex;

    private bool isTyping;
    private bool canProceed;

    [Header("키보드 진행")]
    [Tooltip("이 중 하나라도 열려 있으면 Space로 대사를 넘기지 않음 (메뉴, 로그, 저장/불러오기 창 등)")]
    [SerializeField] private GameObject[] blockingPanels;

    private int lastAdvanceFrame = -1;   // 같은 프레임에 두 번 넘어가는 것 방지

    private string currentFullText;

    private Coroutine typingCoroutine;
    private Coroutine inputDelayCoroutine;

    private Action onDialogueFinished;

    private void Awake()
    {
        if (clickArea != null)
        {
            clickArea.onClick.AddListener(OnDialogueClicked);
        }

        ResetDialogueUI();
    }

    private void OnDestroy()
    {
        if (clickArea != null)
        {
            clickArea.onClick.RemoveListener(OnDialogueClicked);
        }
    }

    public void StartDialogue(
        DialogueLine[] lines,
        Action finishedCallback = null)
    {
        if (lines == null || lines.Length == 0)
        {
            Debug.LogWarning("대사 출력 시작.");
            finishedCallback?.Invoke();
            return;
        }

        StopDialogueCoroutines();

        currentLines = lines;
        currentLineIndex = 0;
        onDialogueFinished = finishedCallback;

        gameObject.SetActive(true);

        ShowCurrentLine();
    }

    public void ShowSingleLine(
        string speaker,
        string dialogue,
        Action finishedCallback = null)
    {

        DialogueLine[] singleLine =
        {
            new DialogueLine
            {
                speaker = speaker,
                dialogue = dialogue
            }
        };

        StartDialogue(singleLine, finishedCallback);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Space)) return;

        if (TutorialUI.IsBlocking) return;

        // 대화창이 꺼져 있으면(CG, 페이드, 선택지 등) 무시
        if (dialogueRoot != null && !dialogueRoot.activeInHierarchy) return;

        // 메뉴·로그·저장 창이 열려 있으면 무시
        if (blockingPanels != null)
        {
            foreach (GameObject panel in blockingPanels)
                if (panel != null && panel.activeInHierarchy) return;
        }

        // 마지막으로 누른 버튼이 Space로 다시 눌리지 않게 선택 해제
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        OnDialogueClicked();
    }

    public void OnDialogueClicked()
    {
        if (Time.frameCount == lastAdvanceFrame) return;
        lastAdvanceFrame = Time.frameCount;  

        if (isTyping)
        {
            CompleteTypingImmediately();
            return;
        }

        if (!canProceed)
        {
            return;
        }

        ShowNextLine();
    }

    private void ShowCurrentLine()
    {
        if (currentLines == null ||
            currentLineIndex < 0 ||
            currentLineIndex >= currentLines.Length)
        {
            FinishDialogue();
            return;
        }

        DialogueLine currentLine = currentLines[currentLineIndex];
        // 대화 내용 로그에 저장
        if (dialogueLogManager != null)
        {
            dialogueLogManager.AddLog(
                currentLine.speaker,
                currentLine.dialogue
            );
        }

        bool hasSpeaker =!string.IsNullOrWhiteSpace(currentLine.speaker);

        if (nameBG != null)
        {
            nameBG.SetActive(hasSpeaker);
        }

        speakerText.text =
            hasSpeaker
                ? currentLine.speaker
                : string.Empty;

        currentFullText = currentLine.dialogue ?? string.Empty;

        dialogueText.text = string.Empty;
        nextIndicator.SetActive(false);

        isTyping = true;
        canProceed = false;

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }

        typingCoroutine = StartCoroutine(TypeLineRoutine());
    }

    private IEnumerator TypeLineRoutine()
    {
        foreach (char character in currentFullText)
        {
            dialogueText.text += character;

            yield return new WaitForSecondsRealtime(typingSpeed);
            if (char.IsLetterOrDigit(character)) SFXPlayer.Instance?.PlayTyping();
        }

        typingCoroutine = null;
        isTyping = false;

        StartNextInputDelay();
    }

    private void CompleteTypingImmediately()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        dialogueText.text = currentFullText;

        isTyping = false;

        StartNextInputDelay();
    }

    private void StartNextInputDelay()
    {
        if (inputDelayCoroutine != null)
        {
            StopCoroutine(inputDelayCoroutine);
        }

        inputDelayCoroutine =
            StartCoroutine(EnableNextInputRoutine());
    }

    private IEnumerator EnableNextInputRoutine()
    {
        yield return new WaitForSecondsRealtime(nextInputDelay);

        canProceed = true;
        nextIndicator.SetActive(true);

        inputDelayCoroutine = null;
    }

    private void ShowNextLine()
    {
        canProceed = false;
        nextIndicator.SetActive(false);

        currentLineIndex++;

        if (currentLineIndex >= currentLines.Length)
        {
            FinishDialogue();
            return;
        }

        ShowCurrentLine();
    }

    private void FinishDialogue()
    {
        StopDialogueCoroutines();

        speakerText.text = string.Empty;
        dialogueText.text = string.Empty;
        if (nameBG != null)
        {
            nameBG.SetActive(false);
        }
        nextIndicator.SetActive(false);

        Action finishedCallback = onDialogueFinished;

        currentLines = null;
        currentLineIndex = 0;
        currentFullText = string.Empty;
        onDialogueFinished = null;

        gameObject.SetActive(false);

        finishedCallback?.Invoke();
    }

    private void StopDialogueCoroutines()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        if (inputDelayCoroutine != null)
        {
            StopCoroutine(inputDelayCoroutine);
            inputDelayCoroutine = null;
        }

        isTyping = false;
        canProceed = false;
    }

    private void ResetDialogueUI()
    {
        if (nameBG != null)
        {
            nameBG.SetActive(false);
        }
        if (speakerText != null)
        {
            speakerText.text = string.Empty;
        }

        if (dialogueText != null)
        {
            dialogueText.text = string.Empty;
        }

        if (nextIndicator != null)
        {
            nextIndicator.SetActive(false);
        }
    }
    
    // 글자 없이 빈 대화창만 보여준다 (튜토리얼용)
    public void ShowEmpty()
    {
        gameObject.SetActive(true);
        ShowDialogueUI();
        ResetDialogueUI();
        if (nextIndicator != null) nextIndicator.SetActive(true);
    }

    public void ShowDialogueUI()
    {
        if (dialogueRoot != null)
        {
            dialogueRoot.SetActive(true);
        }
    }
    public void HideDialogueUI()
    {
        if (dialogueRoot != null)
        {
            dialogueRoot.SetActive(false);
        }
    }

    /// <summary>
    /// 현재 출력 중인 대사의 타이핑 연출을 즉시 완료합니다. (스킵용)
    /// </summary>
    public void ForceCompleteTyping()
    {
        if (isTyping)
        {
            CompleteTypingImmediately();
        }
    }

    /// <summary>
    /// 현재 대사를 즉시 종료하고 완료 콜백을 호출합니다. (스킵용)
    /// </summary>
    public void ForceFinishDialogue()
    {
        FinishDialogue();
    }
}