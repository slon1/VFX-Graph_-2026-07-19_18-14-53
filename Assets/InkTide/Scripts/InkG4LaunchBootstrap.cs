using UnityEngine;

/// <summary>Applies G4 probe flags before the match starts.</summary>
[DefaultExecutionOrder(-100)]
public sealed class InkG4LaunchBootstrap : MonoBehaviour
{
    private void Awake()
    {
        if (!InkG4Launch.TryGetProbe(out bool mixed, out string upgrade, out bool left, out int seed, out bool loop))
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
            match.ConfigureProbe(mixed, left, seed, start);
        }

        if (probe != null)
        {
            probe.Configure(mixed, left, seed, loop, start);
            probe.enabled = true;
        }
    }
}
