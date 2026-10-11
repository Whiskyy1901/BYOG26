using System.Collections;
using UnityEngine;

/// <summary>
/// Pops an object in from zero scale with a little overshoot.
/// The WaveManager adds this at spawn time, so enemy prefabs don't need it.
/// </summary>
public class SpawnPop : MonoBehaviour
{
    public void Play(float duration)
    {
        StartCoroutine(Pop(Mathf.Max(0.01f, duration)));
    }

    private IEnumerator Pop(float duration)
    {
        Vector3 targetScale = transform.localScale;
        Enemy enemy = GetComponent<Enemy>();
        Rigidbody2D rb = GetComponent<Rigidbody2D>();

        // Inert while popping in: can't move, attack, or be hit
        if (enemy != null) enemy.enabled = false;
        if (rb != null) rb.simulated = false;

        transform.localScale = Vector3.zero;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            transform.localScale = targetScale * EaseOutBack(Mathf.Clamp01(t));
            yield return null;
        }

        transform.localScale = targetScale;

        if (rb != null) rb.simulated = true;
        if (enemy != null) enemy.enabled = true;

        Destroy(this);
    }

    // Shoots past 1 and settles back, which is what gives the "punch"
    private static float EaseOutBack(float t)
    {
        const float c1 = 2.2f; // bigger = more overshoot
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}