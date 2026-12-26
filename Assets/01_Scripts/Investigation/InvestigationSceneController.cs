using UnityEngine;
using UnityEngine.UI;

public class InvestigationSceneController : MonoBehaviour
{
    [Header("Controllers")]
    [SerializeField]
    private InvestigationManager investigationManager;

    [Header("Scene")]
    [SerializeField]
    private Image backgroundImage;

    [SerializeField]
    private Transform stageRoot;

    [Header("Stage Data")]
    [SerializeField]
    private InvestigationStageData chapter1RoofData;

    [SerializeField]
    private InvestigationStageData chapter1GroundData;

    [Tooltip("스테이지2 유정의 방 (FindScene_Room에서 연결)")]   // ← 추가
    [SerializeField]
    private InvestigationStageData chapter1RoomData;

    [Header("Stage 3")]
    [SerializeField] private InvestigationStageData chapter1ClassroomAData;   // 1차 탐색 (일반 교실)
    [SerializeField] private InvestigationStageData chapter1ClassroomBData;   // 2차 탐색 (왜곡된 교실)
    [SerializeField] private InvestigationStageData chapter1StairsData;       // 옥상 계단 (열쇠)

    private GameObject currentStageObject;

    private void Start()
    {
        if (GameProgressManager.Instance == null)
        {
            Debug.LogError(
                "GameProgressManager가 없습니다."
            );
            return;
        }

        InvestigationStageData data =
            GetStageData();

        if (data == null)
        {
            Debug.LogError(
                $"현재 단계에 맞는 조사 데이터가 없습니다: " +
                $"{GameProgressManager.Instance.CurrentStep}"
            );
            return;
        }

        LoadStage(data);
    }

    private InvestigationStageData GetStageData()
    {
        switch (GameProgressManager.Instance.CurrentStep)
        {
            case GameFlowStep.InvestigationRoof:
                return chapter1RoofData;

            case GameFlowStep.InvestigationGround:
                return chapter1GroundData;

            case GameFlowStep.Chapter1Stage2InvestigationRoom:
                return chapter1RoomData;

            case GameFlowStep.Chapter1Stage3InvestigationA:
                return chapter1ClassroomAData;

            case GameFlowStep.Chapter1Stage3InvestigationB:
                return chapter1ClassroomBData;

            case GameFlowStep.Chapter1Stage3InvestigationStairs:
                return chapter1StairsData;

            default:
                return null;
        }
    }

    private void LoadStage(InvestigationStageData data)
    {
        // 배경 교체
        if (backgroundImage != null)
        {
            backgroundImage.sprite =
                data.backgroundSprite;
        }

        // 기존 조사 Stage 제거
        if (currentStageObject != null)
        {
            Destroy(currentStageObject);
        }

        // 새로운 조사 Stage 생성
        currentStageObject = Instantiate(
            data.stagePrefab,
            stageRoot
        );

        // 위치 초기화
        RectTransform rect =
            currentStageObject.GetComponent<RectTransform>();

        if (rect != null)
        {
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        // investigationManager 참조가 null이거나 Missing인 경우 싱글톤 Instance로 자동 할당
        if (investigationManager == null)
        {
            investigationManager = InvestigationManager.Instance;
        }

        // InvestigationManager에게 새 조사 오브젝트 목록 등록 (한 번만 호출)
        if (investigationManager != null)
        {
            investigationManager.InitializeStage(currentStageObject.transform);
            if (TutorialUI.Instance != null) TutorialUI.Instance.TryShow();
        }
        else
        {
            Debug.LogError("InvestigationManager를 찾을 수 없습니다.");
        }
    }
}