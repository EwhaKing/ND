using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using TMPro;


public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance { get; private set; }
    [SerializeField] GameObject panel;
    [SerializeField] Button backButton;

    [Header("탭 (그래픽, 사운드, 키 순서)")]
    [SerializeField] Button[] tabs;
    [SerializeField] GameObject[] pages;
    [SerializeField] Sprite[] whiteSprites, greenSprites;   // 이미지 받기 전엔 비워두기
    [SerializeField] Color greenColor = new Color(0.65f, 1f, 0.82f);

    [Header("사운드")]
    [SerializeField] AudioMixer mixer;
    [SerializeField] Slider bgmSlider, sfxSlider;

    [Header("그래픽")]
    [SerializeField] TMP_Text resText, winText;
    [SerializeField] Button resLeft, resRight, winLeft, winRight;

    readonly Vector2Int[] sizes = { new(1280, 720), new(1600, 900), new(1920, 1080) };
    int current, hovered = -1, resIndex;
    bool windowed;

    void Awake()
    {
        if (Instance != null)   // 이미 있으면 새로 생긴 것은 삭제
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;

        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i].onClick.AddListener(() => ShowTab(index));

            var trigger = tabs[i].gameObject.AddComponent<EventTrigger>();
            AddEvent(trigger, EventTriggerType.PointerEnter, () => { hovered = index; RefreshTabs(); });
            AddEvent(trigger, EventTriggerType.PointerExit, () => { hovered = -1; RefreshTabs(); });
        }

        backButton.onClick.AddListener(() => panel.SetActive(false));
        bgmSlider.onValueChanged.AddListener(v => SetVolume("BGMVolume", v));
        sfxSlider.onValueChanged.AddListener(v => SetVolume("SFXVolume", v));
        resLeft.onClick.AddListener(() => { resIndex--; ApplyScreen(); });
        resRight.onClick.AddListener(() => { resIndex++; ApplyScreen(); });
        winLeft.onClick.AddListener(() => { windowed = false; ApplyScreen(); });   // 왼쪽 = OFF
        winRight.onClick.AddListener(() => { windowed = true; ApplyScreen(); });   // 오른쪽 = ON
    }
    
    void Start()
    {
        // 저장해 둔 값 불러오기
        float bgm = PlayerPrefs.GetFloat("BGMVolume", 0.4f);
        float sfx = PlayerPrefs.GetFloat("SFXVolume", 0.4f);
        bgmSlider.SetValueWithoutNotify(bgm);
        sfxSlider.SetValueWithoutNotify(sfx);
        SetVolume("BGMVolume", bgm);
        SetVolume("SFXVolume", sfx);

        int width = PlayerPrefs.GetInt("Width", 1920);
        resIndex = System.Array.FindIndex(sizes, s => s.x == width);
        if (resIndex < 0) resIndex = sizes.Length - 1;
        windowed = PlayerPrefs.GetInt("Windowed", 0) == 1;

        ApplyScreen();
        ShowTab(0);

        panel.SetActive(false);  
        
    }

    public void Open()   // 로비의 설정 버튼 OnClick에 연결
    {
        panel.SetActive(true);
        hovered = -1;
        ShowTab(0);
    }

    void ShowTab(int index)
    {
        current = index;
        for (int i = 0; i < pages.Length; i++)
            pages[i].SetActive(i == index);
        RefreshTabs();
    }

    void RefreshTabs()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            bool green = i == current || i == hovered;
            var label = tabs[i].GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = green ? greenColor : Color.white;

            if (whiteSprites.Length == tabs.Length && greenSprites.Length == tabs.Length)
            {
                tabs[i].image.sprite = green ? greenSprites[i] : whiteSprites[i];
                tabs[i].image.color = Color.white;
            }
        }
    }

    void SetVolume(string key, float value)
    {
        mixer.SetFloat(key, Mathf.Log10(Mathf.Max(value, 0.0001f)) * 20f);
        PlayerPrefs.SetFloat(key, value);
    }

    void ApplyScreen()
    {
        var size = sizes[resIndex];
        Screen.SetResolution(size.x, size.y,
            windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow);
        PlayerPrefs.SetInt("Width", size.x);
        PlayerPrefs.SetInt("Windowed", windowed ? 1 : 0);
        RefreshScreenUI();
    }

    void RefreshScreenUI()
    {
        resText.text = $"{sizes[resIndex].x} x {sizes[resIndex].y}";
        winText.text = windowed ? "ON" : "OFF";

        // 해상도: 끝에 도달하면 그쪽 화살표 숨김
        resLeft.gameObject.SetActive(resIndex > 0);
        resRight.gameObject.SetActive(resIndex < sizes.Length - 1);

        // 창 모드: OFF면 오른쪽만, ON이면 왼쪽만 보임
        winLeft.gameObject.SetActive(windowed);
        winRight.gameObject.SetActive(!windowed);
    }

    void AddEvent(EventTrigger trigger, EventTriggerType type, UnityAction action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }


    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                if (button.name == "SettingsButton")
                    button.onClick.AddListener(Open);
    }
}