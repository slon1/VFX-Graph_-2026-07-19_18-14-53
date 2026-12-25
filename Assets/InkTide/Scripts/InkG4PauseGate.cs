using UnityEngine;

/// <summary>Decides the G4 wave-choice pause before combat input and fire clocks.</summary>
[DefaultExecutionOrder(-110)]
public sealed class InkG4PauseGate : MonoBehaviour
{
    [SerializeField] private InkMatchController match;

    private void Awake()
    {
        if (match == null)
        {
            match = GetComponent<InkMatchController>();
        }
    }

    private void Update()
    {
        match?.TickEarlyPause();
    }
}
