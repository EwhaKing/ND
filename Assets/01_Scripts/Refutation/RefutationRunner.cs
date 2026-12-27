using System;
using System.Collections.Generic;
using UnityEngine;

public class RefutationRunner : MonoBehaviour
{
    [Serializable]
    public struct StageMapping
    {
        [Tooltip("GameProgressManager의 CurrentStep 값")]
        public GameFlowStep step;
        
        [Tooltip("해당 Step에서 실행할 논파 StageData")]
        public RefutationData stageData;
    }

    [Header("기존 매니저 연결")]
    [SerializeField] private ChatDialogueManager dialogueManager;
    [SerializeField] private RefutationDatabase refutationDatabase;
    [SerializeField] private RefutationManager refutationManager;
    [SerializeField] private StandingController standingController;
    [SerializeField] private Fade fadeController;
    [SerializeField] private CGController cgController;

    [Header("UI 그룹 제어")]
    [SerializeField] private GameObject generalDialogueGroup;
    [SerializeField] private GameObject refutationUIGroup;

    [Header("논파 데이터 매핑")]
    [SerializeField] private List<StageMapping> stageMappings;

    private RefutationData currentStageData;

    private void Start()
    {
        if (GameProgressManager.Instance == null)
        {
            Debug.LogError("[RefutationRunner] GameProgressManager가 존재하지 않습니다.");
            return;
        }

        currentStageData = GetStageDataByCurrentStep();

        if (currentStageData == null)
        {
            Debug.LogError($"[RefutationRunner] 현재 Step({GameProgressManager.Instance.CurrentStep})에 매핑된 RefutationData가 없습니다.");
            return;
        }

        RunStage(currentStageData);
    }

    private RefutationData GetStageDataByCurrentStep()
    {
        GameFlowStep currentStep = GameProgressManager.Instance.CurrentStep;

        foreach (var map in stageMappings)
        {
            if (map.step == currentStep)
            {
                return map.stageData;
            }
        }

        return null;
    }

    public void RunStage(RefutationData data)
    {
        currentStageData = data;
        if (currentStageData == null) return;

        if (refutationDatabase != null && currentStageData.refutationCsv != null)
        {
            refutationDatabase.Initialize(currentStageData.refutationCsv, currentStageData.customWrongCsv);
        }

        if (refutationManager != null)
        {
            refutationManager.InitializeDatabase(currentStageData);
        }

        RunSteps(currentStageData.steps, 0, () => FinishStage(true));
    }

    /// steps를 index부터 순서대로 실행하고, 모두 끝나면 onComplete 호출
    /// (본편 연출과 실패 연출이 함께 사용)
    private void RunSteps(List<RefutationStep> steps, int index, Action onComplete, bool isFailSequence = false)
    {
        if (steps == null || index >= steps.Count)
        {
            onComplete?.Invoke();
            return;
        }

        RefutationStep step = steps[index];
        Action next = () => RunSteps(steps, index + 1, onComplete, isFailSequence);

        switch (step.stepType)
        {
            case RefutationStepType.Fade:
                if (fadeController != null)
                    fadeController.FadeIn(step.fadeDuration, 0f, next);
                else
                    next();
                break;

            case RefutationStepType.StandingShow:
                if (standingController != null && step.stands != null)
                    standingController.SetSprite(step.stands);
                next();
                break;

            case RefutationStepType.DialogueGroup:
                if (generalDialogueGroup != null) generalDialogueGroup.SetActive(true);
                if (refutationUIGroup != null) refutationUIGroup.SetActive(false);
                RunDialogueGroupStep(step.dialogueGroupId, next);
                break;

            case RefutationStepType.RefutationGame:
                // 실패 연출 안에서 논파를 다시 시작하면 흐름이 중첩되므로 건너뜀
                if (isFailSequence)
                {
                    Debug.LogWarning("[RefutationRunner] failSteps의 RefutationGame 단계는 무시합니다.");
                    next();
                    break;
                }

                if (generalDialogueGroup != null) generalDialogueGroup.SetActive(false);
                if (refutationUIGroup != null) refutationUIGroup.SetActive(true);

                if (refutationManager != null)
                {
                    refutationManager.StartRefutation(
                        step.testimonyIds,
                        onSuccess: () => PlaySuccessDialogue(next),
                        // 실패 연출 후 같은 논파 Step부터 재도전
                        onFail: () => RunFailSteps(step, () => RunSteps(steps, index, onComplete))
                    );
                    if (TutorialUI.Instance != null) TutorialUI.Instance.TryShow();
                }
                else
                {
                    next();
                }
                break;

            case RefutationStepType.CGShow:
                if (cgController != null && step.cgSprite != null)
                    cgController.Show(step.cgSprite, next);
                else
                    next();
                break;

            case RefutationStepType.MiniGame:
                Debug.LogWarning("[RefutationRunner] 미니게임 단계 호출");
                next();
                break;
        }
    }

    // 제출한 정답 단서에 맞는 대사가 있으면 출력한 뒤 다음 Step으로 진행
    private void PlaySuccessDialogue(Action onComplete)
    {
        string groupId = refutationManager.SuccessDialogueId;

        if (refutationDatabase == null || refutationDatabase.GetDialogueGroup(groupId) == null)
        {
            onComplete?.Invoke();
            return;
        }

        if (generalDialogueGroup != null) generalDialogueGroup.SetActive(true);
        if (refutationUIGroup != null) refutationUIGroup.SetActive(false);
        RunDialogueGroupStep(groupId, onComplete);
    }

    private void RunDialogueGroupStep(string groupId, Action onComplete)
    {
        var rawDataList = refutationDatabase != null ? refutationDatabase.GetDialogueGroup(groupId) : null;

        if (rawDataList == null || rawDataList.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        if (dialogueManager != null)
        {
            dialogueManager.gameObject.SetActive(true);
            dialogueManager.ShowDialogueUI();
            
            // 대사를 한 줄씩 순차적으로 재생하며 스탠딩 강조를 제어합니다.
            PlayDialogueLine(rawDataList, 0, onComplete);
        }
        else
        {
            onComplete?.Invoke();
        }
    }

    // 대사를 한 줄씩 처리하는 재귀/순차 메서드
    private void PlayDialogueLine(IList<RefutationDatabase.RefutationEntry> rawDataList, int index, Action onComplete)
    {
        if (index >= rawDataList.Count)
        {
            // 모든 대사가 끝나면 다음 스텝으로 진행
            onComplete?.Invoke();
            return;
        }

        var item = rawDataList[index];

        // 1. 현재 대사를 치는 캐릭터의 스탠딩을 밝게, 나머지를 회색조로 처리
        if (standingController != null)
        {
            string targetStand = !string.IsNullOrWhiteSpace(item.standName) ? item.standName : item.character;
            standingController.SetColor(targetStand);
            
            // 표정이 있다면 표정까지 함께 동적 제어
            if (!string.IsNullOrWhiteSpace(item.expression))
            {
                standingController.SetExpression(item.expression);
            }
        }

        // 2. 한 줄의 대사를 출력하고, 클릭해서 다음 줄로 넘어갈 때 콜백으로 다음 인덱스 호출
        if (dialogueManager != null)
        {
            dialogueManager.ShowSingleLine(item.character, item.dialogue, () => {
                PlayDialogueLine(rawDataList, index + 1, onComplete);
            });
        }
        else
        {
            onComplete?.Invoke();
        }
    }

    /// 논파 실패 (목숨 소진): 실패 연출 → 실패한 논파 지점에서 재도전
    /// (획득한 단서와 앞선 논파 진행은 유지)
    private void RunFailSteps(RefutationStep failedStep, Action retry)
    {
        Debug.Log("[RefutationRunner] 논파 실패 → 실패 연출 후 재도전");
        RunSteps(GetFailSteps(failedStep), 0, retry, true);
    }

    // 논파별 실패 연출이 필요해지면 이 메서드만 수정
    private List<RefutationStep> GetFailSteps(RefutationStep failedStep)
    {
        return currentStageData.failSteps; // 지금은 모든 논파 공통
    }

    private void FinishStage(bool isSuccess)
    {
        Debug.Log($"[RefutationRunner] 스테이지 완료 콜백 호출 (성공 여부: {isSuccess})");

        GameProgressManager.Instance?.OnRefutationFinished(isSuccess);
    }
}