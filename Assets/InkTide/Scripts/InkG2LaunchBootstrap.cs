using UnityEngine;

/// <summary>
/// Always-on Perf bootstrap. Pair flags enable InkG2PairCompare and turn off
/// the regular stroke and fire drivers before they can start a cycle.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class InkG2LaunchBootstrap : MonoBehaviour
{
    private void Awake()
    {
        InkG2Launch.ApplyPairIfRequested(gameObject);
    }
}
