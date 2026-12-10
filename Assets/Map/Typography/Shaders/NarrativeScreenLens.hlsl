float NarrativeLensScale(float2 p, float strength)
{
    return 1.0 - 0.35 * strength * min(dot(p, p * float2(1.0, 0.65)), 2.0);
}

// Bow the message outward at its center while the sides recede.
float2 NarrativeLens(float2 p, float strength)
{
    float2 warped = p * NarrativeLensScale(p, strength);
    warped.y += strength * min(p.x * p.x, 1.0);
    return warped;
}

float2 NarrativeLensInverse(float2 p, float strength)
{
    // For the narrow strength range, two corrections keep the aura aligned.
    float2 source = p + (p - NarrativeLens(p, strength));
    return source + (p - NarrativeLens(source, strength));
}
