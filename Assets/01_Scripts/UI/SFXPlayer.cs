using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Audio 프리팹 안의 SFXPlayer 오브젝트에 붙이기
// 처음 만들어진 하나가 씬이 바뀌어도 계속 남는다 (법봉 소리나 빗소리가 씬 이동에 끊기지 않게)
public class SFXPlayer : MonoBehaviour
{
    public static SFXPlayer Instance { get; private set; }

    [Header("효과음 (비워두면 소리만 안 남)")]
    [SerializeField] AudioClip itemGetClip;  // 아이템 획득
    [SerializeField] AudioClip refuteClip;   // 논파 성공
    [SerializeField] AudioClip wrongClip;    // 틀린 증거
    [SerializeField] AudioClip gavelClip;    // 법봉 (심판 결정)
    [SerializeField] AudioClip pageClip;     // 수첩 열고 닫기, 페이지 넘기기
    [SerializeField] AudioClip combineClip;  // 단서 연상 성공
    [SerializeField] AudioClip photoClip;    // 기억 조각 크게 보기

    [Header("버튼 누르는 소리")]
    [SerializeField] AudioClip clickClip;
    [Tooltip("누르는 소리를 내지 않을 버튼의 오브젝트 이름 (대사 넘기기, 따로 소리가 나는 버튼)")]
    [SerializeField] string[] silentButtons =
    {
        "ClickArea", "HideClickArea", "ScreenClickArea", "CG", "SpeechBubble",
        "ANDButton", "ENDButton", "CombineButton", "next", "pre"
    };

    [Header("대사 타자 소리")]
    [Tooltip("Typing_Keys.wav (키 소리 여러 개가 0.16초 간격으로 들어 있음)")]
    [SerializeField] AudioClip typingClip;
    [SerializeField, Range(0f, 1f)] float typingVolume = 0.5f;

    [Header("반복 소리")]
    [SerializeField] float loopFadeTime = 0.5f;      // 멈출 때 작아지는 시간
    [SerializeField] string lobbyScene = "LobbyScene"; // 이 씬에 오면 반복 소리를 끈다

    AudioSource source;
    AudioSource loopSource;
    AudioSource typingSource;
    AudioClip[] keySounds;
    float nextTypingTime;
    readonly List<RaycastResult> hits = new List<RaycastResult>();
    Coroutine loopFade;

    void Awake()
    {
        if (Instance != null)   // 이미 있으면 새로 생긴 것은 삭제
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        source = GetComponent<AudioSource>();

        loopSource = AddSource();
        loopSource.loop = true;
        typingSource = AddSource();
        SliceTypingClip();

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 효과음 음량 설정을 따라가는 재생기를 하나 더 만든다
    AudioSource AddSource()
    {
        AudioSource added = gameObject.AddComponent<AudioSource>();
        added.outputAudioMixerGroup = source.outputAudioMixerGroup;
        added.playOnAwake = false;
        return added;
    }

    void OnDestroy()
    {
        if (Instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == lobbyScene) StopLoop();
    }

    // ───────────── 한 번만 나는 소리 ─────────────

    public void PlayItemGet() => Play(itemGetClip);
    public void PlayRefute() => Play(refuteClip);
    public void PlayWrong() => Play(wrongClip);
    public void PlayGavel() => Play(gavelClip);
    public void PlayPage() => Play(pageClip);
    public void PlayPhoto() => Play(photoClip);

    // 연상 소리가 없으면 원래처럼 획득 소리를 낸다
    public void PlayCombine() => Play(combineClip != null ? combineClip : itemGetClip);

    public void Play(AudioClip clip, float volume = 1f)
    {
        if (clip != null) source.PlayOneShot(clip, volume);
    }

    // ───────────── 버튼 누르는 소리 ─────────────

    // 버튼마다 따로 연결하지 않아도, 눌린 것이 버튼이면 소리를 낸다
    void Update()
    {
        if (clickClip == null || !Input.GetMouseButtonDown(0)) return;

        Button button = FindPressedButton();
        if (button == null || !button.IsInteractable()) return;
        if (System.Array.IndexOf(silentButtons, button.name) >= 0) return;
        if (button.GetComponent<ClueInteract>() != null) return;   // 단서는 획득 소리가 난다

        Play(clickClip);
    }

    Button FindPressedButton()
    {
        if (EventSystem.current == null) return null;

        PointerEventData pointer = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
        EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0) return null;

        // 맨 위에 있는 것만 본다. 다른 창에 가려진 버튼은 소리가 나지 않는다
        GameObject target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        return target != null ? target.GetComponent<Button>() : null;
    }

    // ───────────── 대사 타자 소리 ─────────────

    // 글자가 하나 나올 때마다 부르면, 사람이 치는 정도의 간격으로만 소리를 낸다
    public void PlayTyping()
    {
        if (keySounds == null || Time.unscaledTime < nextTypingTime) return;

        nextTypingTime = Time.unscaledTime + Random.Range(0.075f, 0.15f);
        typingSource.pitch = Random.Range(0.96f, 1.04f);
        typingSource.PlayOneShot(keySounds[Random.Range(0, keySounds.Length)], typingVolume * Random.Range(0.7f, 1f));
    }

    // 한 파일에 이어 붙인 키 소리를 하나씩 잘라 둔다
    void SliceTypingClip()
    {
        if (typingClip == null) return;
        typingClip.LoadAudioData();

        const float keyLength = 0.16f;
        int keySamples = Mathf.RoundToInt(keyLength * typingClip.frequency);
        AudioClip[] sliced = new AudioClip[Mathf.Max(1, typingClip.samples / keySamples)];

        for (int i = 0; i < sliced.Length; i++)
        {
            float[] samples = new float[keySamples * typingClip.channels];
            if (!typingClip.GetData(samples, i * keySamples))
            {
                Debug.LogWarning("[SFXPlayer] Typing Clip의 Load Type을 Decompress On Load로 바꿔 주세요.", this);
                return;
            }

            sliced[i] = AudioClip.Create("Key" + i, keySamples, typingClip.channels, typingClip.frequency, false);
            sliced[i].SetData(samples, 0);
        }
        keySounds = sliced;
    }

    // ───────────── 반복되는 소리 (비, 물) ─────────────

    // 같은 소리가 이미 나고 있으면 처음부터 다시 틀지 않고 이어간다
    public void PlayLoop(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;

        if (loopFade != null)
        {
            StopCoroutine(loopFade);
            loopFade = null;
        }

        loopSource.volume = volume;
        if (loopSource.isPlaying && loopSource.clip == clip) return;

        loopSource.clip = clip;
        loopSource.Play();
    }

    public void StopLoop()
    {
        if (!loopSource.isPlaying || loopFade != null) return;
        loopFade = StartCoroutine(FadeOutLoop());
    }

    IEnumerator FadeOutLoop()
    {
        float startVolume = loopSource.volume;

        for (float t = 0f; t < loopFadeTime; t += Time.unscaledDeltaTime)
        {
            loopSource.volume = Mathf.Lerp(startVolume, 0f, t / loopFadeTime);
            yield return null;
        }

        loopSource.Stop();
        loopFade = null;
    }
}