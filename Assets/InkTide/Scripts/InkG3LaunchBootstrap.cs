using UnityEngine;

/// <summary>Applies G3 pair flags before the match starts.</summary>
[DefaultExecutionOrder(-100)]
public sealed class InkG3LaunchBootstrap : MonoBehaviour
{
    private void Awake()
    {
        if (!InkG3Launch.TryGetPair(out int pairIndex, out bool prepared, out bool bonus))
        {
            return;
        }

        InkG3PairCompare pair = GetComponent<InkG3PairCompare>();
        InkMatchController match = GetComponent<InkMatchController>();
        InkG3PerfDriver driver = GetComponent<InkG3PerfDriver>();
        if (driver != null)
        {
            driver.enabled = false;
        }

        if (match != null)
        {
            match.SetBonusEnabled(bonus);
        }

        if (pair != null)
        {
            pair.Configure(pairIndex, prepared, bonus);
            pair.enabled = true;
        }
    }
}
