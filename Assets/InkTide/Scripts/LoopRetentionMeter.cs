using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Detects a closed stroke and measures how many captured particles stay after 3 s.
/// </summary>
public sealed class LoopRetentionMeter : MonoBehaviour
{
    private const int MaxPoints = 256;
    private const float MinLength = 20f;
    private const float CloseDistance = 6f;
    private const float HoldSeconds = 3f;
    private const int MaxResults = 5;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkInput input;

    private readonly StrokeTrack[] tracks = new StrokeTrack[StrokeGestureRecognizer.MaxFingers];
    private readonly float[] shares = new float[MaxResults];
    private int shareCount;
    private int loopSerial;
    private int pendingIndex = -1;
    private int attemptSerial;
    private float pendingDue;
    private Vector2 pendingCenter;
    private float pendingRadius;
    private int[] capturedIds;
    private int capturedCount;
    private bool waitingRead;
    private bool capturePhase;
    private Vector3[] pendingPositions;
    private uint[] pendingTeams;
    private int pendingReads;
    private bool pendingCapture;
    private int pendingSerial;
    private Vector2 pendingReadCenter;
    private float pendingReadRadius;

    public bool Busy => pendingIndex >= 0 || waitingRead;

    public int ResultCount => shareCount;

    public float LastShare => shareCount > 0 ? shares[shareCount - 1] : float.NaN;

    public float MedianShare
    {
        get
        {
            if (shareCount == 0)
            {
                return float.NaN;
            }

            float[] copy = new float[shareCount];
            for (int i = 0; i < shareCount; i++)
            {
                copy[i] = shares[i];
            }

            System.Array.Sort(copy);
            if ((shareCount & 1) == 1)
            {
                return copy[shareCount / 2];
            }

            return 0.5f * (copy[shareCount / 2 - 1] + copy[shareCount / 2]);
        }
    }

    public void CopyResults(List<float> dest)
    {
        dest.Clear();
        for (int i = 0; i < shareCount; i++)
        {
            dest.Add(shares[i]);
        }
    }

    private void Awake()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }

        if (input == null)
        {
            input = GetComponent<InkInput>();
        }

        EnsureTracks();
    }

    private void EnsureTracks()
    {
        if (tracks[0] != null)
        {
            return;
        }

        for (int i = 0; i < tracks.Length; i++)
        {
            tracks[i] = new StrokeTrack();
        }
    }

    private void Update()
    {
        if (pendingIndex >= 0 && !waitingRead && Time.time >= pendingDue)
        {
            RequestRead(false);
        }
    }

    public void CancelAttempt(string reason)
    {
        attemptSerial++;
        pendingIndex = -1;
        waitingRead = false;
        capturedCount = 0;
        Debug.Log("INK_LOOP cancel reason=" + reason);
    }

    public void BeginStroke(int id, Vector3 worldPos)
    {
        StrokeTrack track = Track(id);
        track.Active = true;
        track.Count = 1;
        track.Points[0] = new Vector2(worldPos.x, worldPos.z);
    }

    public void AddStrokePoint(int id, Vector3 worldPos)
    {
        StrokeTrack track = Track(id);
        if (!track.Active || track.Count >= MaxPoints)
        {
            return;
        }

        track.Points[track.Count] = new Vector2(worldPos.x, worldPos.z);
        track.Count++;
    }

    public void EndStroke(int id)
    {
        StrokeTrack track = Track(id);
        if (!track.Active || track.Count < 2)
        {
            track.Active = false;
            return;
        }

        track.Active = false;
        float length = 0f;
        Vector2 weighted = Vector2.zero;
        for (int i = 1; i < track.Count; i++)
        {
            float seg = Vector2.Distance(track.Points[i - 1], track.Points[i]);
            length += seg;
            weighted += (track.Points[i - 1] + track.Points[i]) * 0.5f * seg;
        }

        if (length < MinLength)
        {
            return;
        }

        if (Vector2.Distance(track.Points[0], track.Points[track.Count - 1]) > CloseDistance)
        {
            return;
        }

        Vector2 center = length > 1e-5f ? weighted / length : track.Points[0];
        float mean = 0f;
        int samples = 0;
        for (int i = 1; i < track.Count; i++)
        {
            float seg = Vector2.Distance(track.Points[i - 1], track.Points[i]);
            Vector2 mid = (track.Points[i - 1] + track.Points[i]) * 0.5f;
            mean += Vector2.Distance(mid, center) * seg;
            samples++;
        }

        float radius = (length > 1e-5f ? mean / length : 0f) + (input != null ? input.StrokeRadius : 3f);
        if (Busy)
        {
            Debug.Log("INK_LOOP skip n=" + (loopSerial + 1) + " reason=busy");
            return;
        }

        pendingCenter = center;
        pendingRadius = radius;
        pendingIndex = 1;
        attemptSerial = loopSerial + 1;
        capturePhase = true;
        RequestRead(true);
    }

    private void RequestRead(bool capture)
    {
        if (world == null || !world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer buffer))
        {
            return;
        }

        waitingRead = true;
        capturePhase = capture;
        pendingCapture = capture;
        pendingSerial = attemptSerial;
        pendingReadCenter = pendingCenter;
        pendingReadRadius = pendingRadius;
        pendingPositions = null;
        pendingTeams = null;
        bool needTeams = world.Effect != null && world.Effect.SkipDeadTeam
            && world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams);
        pendingReads = needTeams ? 2 : 1;
        AsyncGPUReadback.Request(buffer, request => OnPositionRead(request));
        if (needTeams && world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teamBuffer))
        {
            AsyncGPUReadback.Request(teamBuffer, request => OnTeamRead(request));
        }
    }

    private void OnPositionRead(AsyncGPUReadbackRequest request)
    {
        if (pendingSerial != attemptSerial)
        {
            return;
        }

        if (request.hasError)
        {
            waitingRead = false;
            pendingIndex = -1;
            return;
        }

        var data = request.GetData<Vector3>();
        pendingPositions = new Vector3[data.Length];
        for (int i = 0; i < data.Length; i++)
        {
            pendingPositions[i] = data[i];
        }

        pendingReads--;
        TryFinishRead();
    }

    private void OnTeamRead(AsyncGPUReadbackRequest request)
    {
        if (pendingSerial != attemptSerial)
        {
            return;
        }

        if (request.hasError)
        {
            waitingRead = false;
            pendingIndex = -1;
            return;
        }

        var data = request.GetData<uint>();
        pendingTeams = new uint[data.Length];
        for (int i = 0; i < data.Length; i++)
        {
            pendingTeams[i] = data[i];
        }

        pendingReads--;
        TryFinishRead();
    }

    private void TryFinishRead()
    {
        if (pendingReads > 0 || pendingPositions == null)
        {
            return;
        }

        OnRead(pendingPositions, pendingTeams, pendingCapture, pendingSerial, pendingReadCenter, pendingReadRadius);
    }

    private static bool Alive(uint[] teams, int id)
    {
        return teams == null || id < 0 || id >= teams.Length || teams[id] <= 1u;
    }

    private void OnRead(Vector3[] positions, uint[] teams, bool capture, int serial, Vector2 center, float radius)
    {
        waitingRead = false;
        if (serial != attemptSerial)
        {
            return;
        }
        if (capture)
        {
            capturedCount = 0;
            if (capturedIds == null || capturedIds.Length < positions.Length)
            {
                capturedIds = new int[positions.Length];
            }

            float r2 = radius * radius;
            for (int i = 0; i < positions.Length; i++)
            {
                if (!Alive(teams, i))
                {
                    continue;
                }

                float dx = positions[i].x - center.x;
                float dz = positions[i].z - center.y;
                if (dx * dx + dz * dz <= r2)
                {
                    capturedIds[capturedCount] = i;
                    capturedCount++;
                }
            }

            pendingDue = Time.time + HoldSeconds;
            pendingCaptureTime = Time.time;
            loopSerial = serial;
            return;
        }

        int kept = 0;
        float rKeep = radius * radius;
        for (int i = 0; i < capturedCount; i++)
        {
            int id = capturedIds[i];
            if (id < 0 || id >= positions.Length || !Alive(teams, id))
            {
                continue;
            }

            float dx = positions[id].x - center.x;
            float dz = positions[id].z - center.y;
            if (dx * dx + dz * dz <= rKeep)
            {
                kept++;
            }
        }

        float dt = Time.time - pendingCaptureTime;
        string shareText;
        float share = float.NaN;
        if (capturedCount < 100)
        {
            shareText = "na";
        }
        else
        {
            share = capturedCount > 0 ? (float)kept / capturedCount : 0f;
            shareText = share.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            PushShare(share);
        }

        Debug.Log(
            "INK_LOOP n=" + serial +
            " captured=" + capturedCount +
            " kept=" + kept +
            " share=" + shareText +
            " r=" + radius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
            " dt=" + dt.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        pendingIndex = -1;
    }

    private float pendingCaptureTime;

    private void PushShare(float share)
    {
        if (shareCount < MaxResults)
        {
            shares[shareCount] = share;
            shareCount++;
            return;
        }

        for (int i = 1; i < MaxResults; i++)
        {
            shares[i - 1] = shares[i];
        }

        shares[MaxResults - 1] = share;
    }

    private StrokeTrack Track(int id)
    {
        EnsureTracks();
        int slot = id % tracks.Length;
        if (slot < 0)
        {
            slot += tracks.Length;
        }

        return tracks[slot];
    }

    private sealed class StrokeTrack
    {
        public bool Active;
        public int Count;
        public readonly Vector2[] Points = new Vector2[MaxPoints];
    }
}
