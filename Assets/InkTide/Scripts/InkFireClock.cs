using UnityEngine;

/// <summary>
/// Charge, flash and burn on the simulation clock (ADR-072).
/// Flash stays visible for a minimum unscaled time even if a long step skipped the charge end.
/// </summary>
public sealed class InkFireClock
{
    public const float ChargeSeconds = 0.3f;
    public const float FastChargeSeconds = 0.15f;
    public const float TrialChargeSeconds = 0.5f;
    public const float BurnSeconds = 1.5f;
    public const float FlashHoldUnscaled = 0.12f;

    public float Age { get; private set; }
    public float Charge { get; private set; } = ChargeSeconds;
    public bool Started { get; private set; }
    public bool Burning { get; private set; }
    public bool Finished { get; private set; }
    public bool FirstBurnStep { get; private set; }
    public bool FlashVisible { get; private set; }

    private float flashUntilUnscaled;

    public void Start()
    {
        Start(ChargeSeconds);
    }

    public void Start(float chargeSeconds)
    {
        Age = 0f;
        Charge = chargeSeconds > 0f ? chargeSeconds : ChargeSeconds;
        Started = true;
        Burning = false;
        Finished = false;
        FirstBurnStep = false;
        FlashVisible = false;
        flashUntilUnscaled = 0f;
    }

    public void Advance(float simDt, float unscaledNow)
    {
        FirstBurnStep = false;
        if (!Started || Finished)
        {
            FlashVisible = unscaledNow < flashUntilUnscaled;
            return;
        }

        float previous = Age;
        Age += Mathf.Max(simDt, 0f);
        if (!Burning && previous < Charge && Age >= Charge)
        {
            Burning = true;
            FirstBurnStep = true;
            flashUntilUnscaled = unscaledNow + FlashHoldUnscaled;
        }

        if (Burning && Age >= Charge + BurnSeconds)
        {
            Burning = false;
            Finished = true;
        }

        FlashVisible = FirstBurnStep || unscaledNow < flashUntilUnscaled;
    }

    public float Charge01
    {
        get
        {
            if (!Started)
            {
                return 0f;
            }

            return Mathf.Clamp01(Age / Charge);
        }
    }
}
