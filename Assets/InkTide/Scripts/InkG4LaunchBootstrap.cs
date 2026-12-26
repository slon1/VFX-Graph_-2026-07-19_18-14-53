using UnityEngine;

/// <summary>Applies G4 probe flags before the match starts.</summary>
[DefaultExecutionOrder(-100)]
public sealed class InkG4LaunchBootstrap : MonoBehaviour
{
    private void Awake()
    {
        if (InkG4Launch.TryGetControlFastEvery(out int controlFastEvery))
        {
            InkMatchController controlMatch = GetComponent<InkMatchController>();
            controlMatch?.ConfigureControl(controlFastEvery);
            InkG4ControlMatch driver = GetComponent<InkG4ControlMatch>()
                ?? gameObject.AddComponent<InkG4ControlMatch>();
            driver.Configure(controlFastEvery);
            return;
        }

        if (!InkG4Launch.TryGetProbeFull(
                out bool mixed, out string upgrade, out bool left, out int seed, out bool loop,
                out float beaconRadius, out bool repulsionTrial, out bool repulsionField,
                out float repulsionStrength, out bool strokeEnabled, out float capture01,
                out float fireAt, out float fireX, out float fireZ))
        {
            return;
        }

        InkMatchController match = GetComponent<InkMatchController>();
        InkG4Probe probe = GetComponent<InkG4Probe>();
        InkMatchController.Upgrade start = InkMatchController.Upgrade.None;
        if (upgrade == "ignite")
        {
            start = InkMatchController.Upgrade.FastIgnite;
        }
        else if (upgrade == "current")
        {
            start = InkMatchController.Upgrade.StrongCurrent;
        }

        if (match != null)
        {
            match.ConfigureProbe(
                mixed, left, seed, start, beaconRadius,
                repulsionTrial, repulsionField, repulsionStrength);
        }

        if (probe != null)
        {
            probe.Configure(mixed, left, seed, loop, start, strokeEnabled, repulsionTrial, capture01, fireAt, fireX, fireZ);
            probe.enabled = true;
        }
    }
}
