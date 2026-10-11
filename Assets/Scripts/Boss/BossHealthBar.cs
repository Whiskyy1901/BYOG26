using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Put this on an always-active UI object (the Canvas works). The bar itself is the Panel it points at,
/// which stays hidden until a boss spawns, then fades in, tracks the boss's Health, and fades out when it dies.
/// </summary>
public class BossHealthBar : MonoBehaviour
{
    [SerializeField] private WaveManager _waveManager; // auto-found if left empty
    [Tooltip("The bar's root object. It's hidden and shown by this script.")]
    [SerializeField] private GameObject _panel;
    [SerializeField] private Slider _slider;           // Min 0, Max 1
    [SerializeField] private TMP_Text _nameText;       // optional

    [Header("Feel")]
    [Tooltip("Higher = the bar catches up to the boss's health faster.")]
    [SerializeField] private float _fillSmoothing = 8f;
    [SerializeField] private float _fadeSpeed = 4f;

    private Health _bossHealth;
    private CanvasGroup _group;

    private void Awake()
    {
        if (_waveManager == null)
            _waveManager = FindAnyObjectByType<WaveManager>();

        _group = _panel.GetComponent<CanvasGroup>();
        if (_group == null) _group = _panel.AddComponent<CanvasGroup>();

        _group.alpha = 0f;
        _panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (_waveManager != null) _waveManager.OnBossSpawned += HandleBossSpawned;
    }

    private void OnDisable()
    {
        if (_waveManager != null) _waveManager.OnBossSpawned -= HandleBossSpawned;
    }

    private void HandleBossSpawned(GameObject boss, string displayName)
    {
        _bossHealth = boss.GetComponent<Health>();
        if (_bossHealth == null) _bossHealth = boss.GetComponentInChildren<Health>();

        if (_bossHealth == null)
        {
            Debug.LogWarning($"BossHealthBar: {boss.name} has no Health component, so there's nothing to show.", this);
            return;
        }

        if (_nameText != null) _nameText.text = displayName;
        _slider.value = 1f;
        _panel.SetActive(true);
    }

    private void Update()
    {
        bool bossAlive = _bossHealth != null && !_bossHealth.IsDead;

        _group.alpha = Mathf.MoveTowards(_group.alpha, bossAlive ? 1f : 0f, _fadeSpeed * Time.deltaTime);

        // Small pop-in: grows from 85% to full size as it fades in
        _panel.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, _group.alpha);

        if (bossAlive)
        {
            float target = _bossHealth.CurrentHealth / Mathf.Max(0.01f, _bossHealth.MaxHealth);
            _slider.value = Mathf.Lerp(_slider.value, target, 1f - Mathf.Exp(-_fillSmoothing * Time.deltaTime));
        }
        else if (_group.alpha <= 0f && _panel.activeSelf)
        {
            _panel.SetActive(false); // fully faded out, tidy up
        }
    }
}