using UnityEngine;

public class BurnControl : MonoBehaviour
{
    static readonly int DissolveAmountID = Shader.PropertyToID("_DissolveAmount");
    static readonly int DissolveScaleID = Shader.PropertyToID("_DissolveScale");
    static readonly int NoiseStrengthID = Shader.PropertyToID("_Noise_Strength");

    const float SecondsPerFullBurn = 60f;

    [Tooltip("1 = normal burn (1 minute), 2 = twice as fast, 0.5 = half as fast")]
    [SerializeField] private float burnRate = 1f;
    [SerializeField] private float startAmount = 0f;
    [SerializeField] private float endAmount = 1f;
    [SerializeField] private bool playOnStart = true;
    [SerializeField] private bool loop = false;

    [Header("Minimum Paper")]
    [Tooltip("The burn stops advancing here, so there's always an arena left to fight in. " +
             "Lower = more paper left. Tune it by eye with BurnZone's debug grid (green = safe ground).")]
    [SerializeField, Range(0f, 1f)] private float maxAmount = 0.8f;

    [Header("Wave Rollback")]
    [Tooltip("Optional. When assigned, clearing a wave pushes the burn back automatically.")]
    [SerializeField] private WaveManager waveManager;
    [Tooltip("How much Amount is knocked back each time a wave is cleared.")]
    [SerializeField] private float rollbackPerWave = 0.2f;
    [Tooltip("Seconds the rollback takes. The fire holds still while it plays.")]
    [SerializeField] private float rollbackDuration = 2f;

    [Header("Guaranteed Progress")]
    [Tooltip("The lowest the fire can be pushed back to rises by this much every wave cleared. " +
             "Rollback can ease the pressure but never erase it, so the fire always creeps closer. " +
             "This also sets roughly how many waves a run lasts if you clear them quickly.")]
    [SerializeField] private float floorRisePerWave = 0.05f;

    [Header("Loop Noise")]
    [Tooltip("How far Dissolve Scale can move from its starting value each loop")]
    [SerializeField] private float scaleVariation = 3f;
    [Tooltip("How far Noise Strength can move from its starting value each loop")]
    [SerializeField] private float strengthVariation = 0.05f;

    public float Amount { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool IsFinished { get; private set; }
    public bool IsReversing => direction < 0 || _rollbackRemaining > 0f;
    public bool IsAtMax => Mathf.Approximately(Amount, Ceiling);

    public float SpeedMultiplier = 1f;

    // Lowest the burn can currently be rolled back to. Creeps up with every wave cleared.
    public float CurrentFloor => Mathf.Min(Ceiling, Floor + _wavesCleared * floorRisePerWave);

    float ConvertedBurnRate =>
        (endAmount - startAmount) / SecondsPerFullBurn * Mathf.Max(burnRate, 0f);
    public float CurrentRate => ConvertedBurnRate * SpeedMultiplier * direction;

    // Highest Amount the burn is allowed to reach
    float Ceiling => Mathf.Min(Mathf.Max(startAmount, endAmount), maxAmount);
    float Floor => Mathf.Min(startAmount, endAmount);

    Renderer rend;
    MaterialPropertyBlock mpb;
    float baseScale;
    float baseStrength;
    int direction = 1;
    float _rollbackRemaining;
    int _wavesCleared;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        mpb = new MaterialPropertyBlock();

        Material mat = rend.sharedMaterial;
        baseScale = mat.GetFloat(DissolveScaleID);
        baseStrength = mat.GetFloat(NoiseStrengthID);

        SetAmount(startAmount);
    }

    void OnEnable()
    {
        if (waveManager != null) waveManager.OnWaveCleared += HandleWaveCleared;
    }

    void OnDisable()
    {
        if (waveManager != null) waveManager.OnWaveCleared -= HandleWaveCleared;
    }

    void Start()
    {
        if (playOnStart) Play();
    }

    void Update()
    {
        if (!IsPlaying) return;

        float rollbackSpeed = rollbackPerWave / Mathf.Max(0.01f, rollbackDuration);

        // Rain phase: push the burn back and hold the fire still until it's done
        if (_rollbackRemaining > 0f)
        {
            if (Amount > CurrentFloor)
            {
                float step = Mathf.Min(_rollbackRemaining, rollbackSpeed * Time.deltaTime);
                _rollbackRemaining -= step;
                SetAmount(Mathf.Max(CurrentFloor, Amount - step));
                return;
            }

            _rollbackRemaining = 0f; // already down at the floor, nothing left to push back
        }

        // If the floor has risen above the fire, catch up to it smoothly instead of snapping
        float rate = CurrentRate;
        if (Amount < CurrentFloor) rate = Mathf.Max(rate, rollbackSpeed);

        SetAmount(Mathf.Clamp(Amount + rate * Time.deltaTime, Floor, Ceiling));

        if (direction > 0 && Mathf.Approximately(Amount, Ceiling))
        {
            if (loop)
            {
                direction = -1;
            }
            else if (Mathf.Approximately(Ceiling, endAmount))
            {
                // No minimum-paper cap in effect (Max Amount >= End Amount): the paper burns out completely
                IsFinished = true;
                IsPlaying = false;
            }
            // Otherwise: sit at the cap. It stays "playing" so burning resumes after the next rollback.
        }
        else if (direction < 0 && Mathf.Approximately(Amount, startAmount))
        {
            RandomizeNoise();
            direction = 1;
        }
    }

    public void Play()
    {
        if (!IsFinished) IsPlaying = true;
    }

    public void Pause()
    {
        IsPlaying = false;
    }

    /// <summary>Pushes the burn back by this much Amount, played out over Rollback Duration. Calls stack.</summary>
    public void RollBack(float amount)
    {
        if (amount > 0f) _rollbackRemaining += amount;
    }

    public void ResetDissolve()
    {
        IsPlaying = false;
        IsFinished = false;
        direction = 1;
        _rollbackRemaining = 0f;
        _wavesCleared = 0;
        SetAmount(startAmount);
    }

    public void RandomizeNoise()
    {
        float scale = Mathf.Max(0f, baseScale + Random.Range(-scaleVariation, scaleVariation));
        float strength = Mathf.Clamp01(baseStrength + Random.Range(-strengthVariation, strengthVariation));

        rend.GetPropertyBlock(mpb);
        mpb.SetFloat(DissolveScaleID, scale);
        mpb.SetFloat(NoiseStrengthID, strength);
        rend.SetPropertyBlock(mpb);
    }

    public void SetAmount(float amount)
    {
        Amount = amount;
        rend.GetPropertyBlock(mpb);
        mpb.SetFloat(DissolveAmountID, Amount);
        rend.SetPropertyBlock(mpb);
    }

    void HandleWaveCleared(int waveNumber)
    {
        _wavesCleared++; // the floor creeps up first, so the rollback can't push below the new floor
        RollBack(rollbackPerWave);
    }
}