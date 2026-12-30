using UnityEngine;
using UnityEngine.Audio;

// Audio 프리팹 안의 BGMPlayer 오브젝트에 붙이기
// 처음 만들어진 하나가 계속 남아서, 씬이 바뀌어도 같은 음악이면 끊기지 않고 이어진다.
// 씬마다 놓인 Audio 프리팹의 Audio Source에 넣어둔 음악이 그 씬의 기본 음악이 된다 (비워두면 음악 없음)
public class BGMPlayer : MonoBehaviour
{
    public static BGMPlayer Instance { get; private set; }

    [SerializeField, Min(0.01f)] float fadeTime = 0.8f;   // 작아지고 커지는 데 걸리는 시간

    AudioSource source;
    AudioResource target;   // 지금 나와야 하는 음악
    float volume;

    void Awake()
    {
        source = GetComponent<AudioSource>();

        if (Instance != null)   // 이미 있으면 이 씬의 음악만 알려주고 사라진다
        {
            Instance.Change(source.resource);
            source.Stop();
            source.enabled = false;
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        volume = source.volume;
        target = source.resource;
        source.loop = true;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 음악 바꾸기. null을 넣으면 음악이 멈춘다
    public void Change(AudioResource next)
    {
        target = next;
    }

    void Update()
    {
        // 씬을 불러온 직후에는 한 프레임이 길어서, 페이드가 건너뛰지 않게 제한한다
        float step = volume / fadeTime * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool changing = source.resource != target;

        source.volume = Mathf.MoveTowards(source.volume, changing ? 0f : volume, step);

        // 다 작아지면 새 음악으로 바꾼다. 다음 프레임부터 다시 커진다
        if (changing && (source.volume <= 0f || !source.isPlaying))
        {
            source.Stop();
            source.resource = target;
            source.volume = 0f;
            if (target != null) source.Play();
        }
    }
}