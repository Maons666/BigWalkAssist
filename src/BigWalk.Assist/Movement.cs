using UnityEngine;

namespace BigWalk.Assist;

internal sealed class Movement
{
    private PlayerCharacter? _player;
    private TuningOverride? _override;
    internal string Status { get; private set; } = "关闭";

    public void Tick(PlayerCharacter? player, bool enabled, float speed, float jump)
    {
        if (!player || !enabled)
        {
            Restore();
            Status = enabled ? "等待进入游戏" : "关闭";
            return;
        }
        // The caller supplies only WorldManager.localPlayerCharacter.
        var tuning = player!.tunings;
        if (tuning == null) { Status = "等待角色参数"; return; }
        if (!_player || _player!.Pointer != player.Pointer || _override?.Pointer != tuning.Pointer)
        {
            Restore();
            _player = player;
            _override = new TuningOverride(tuning);
            Plugin.Logger.LogInfo("Captured local movement tuning; enhancements can be restored.");
        }
        _override!.Apply(speed, jump);
        Status = $"速度 ×{Mathf.Clamp(speed, 1, 3):0.0} / 跳跃力度 ×{Mathf.Clamp(jump, 1, 2.5f):0.0}";
    }

    public void Restore()
    {
        // A destroyed character can leave a wrapper whose native storage is invalid.
        if (_player) _override?.Restore();
        _player = null;
        _override = null;
    }
}

internal sealed class TuningOverride
{
    private readonly PlayerTunings _tuning;
    private readonly float[] _original;
    private readonly float[] _written = new float[8];
    private bool _applied;
    internal IntPtr Pointer => _tuning.Pointer;

    internal TuningOverride(PlayerTunings tuning)
    {
        _tuning = tuning;
        _original = Read(tuning);
    }

    internal void Apply(float speed, float jump)
    {
        speed = float.IsFinite(speed) ? Mathf.Clamp(speed, 1, 3) : 1;
        jump = float.IsFinite(jump) ? Mathf.Clamp(jump, 1, 2.5f) : 1;
        for (var i = 0; i < _written.Length; i++) _written[i] = _original[i] * (i < 6 ? speed : jump);
        Write(_tuning, _written);
        _applied = true;
    }

    internal void Restore()
    {
        if (!_applied) return;
        var current = Read(_tuning);
        for (var i = 0; i < current.Length; i++)
            if (Mathf.Approximately(current[i], _written[i])) current[i] = _original[i];
        Write(_tuning, current);
        _applied = false;
    }

    internal static float[] Read(PlayerTunings t) => new[]
    {
        t.forwardSpeed, t.forwardSprintSpeed, t.crouchForwardSpeed, t.crouchForwardSprintSpeed,
        t.swimForwardSpeed, t.swimForwardSprintSpeed, t.jumpForce, t.maxUpwardsVelocity
    };

    private static void Write(PlayerTunings t, float[] v)
    {
        t.forwardSpeed = v[0]; t.forwardSprintSpeed = v[1];
        t.crouchForwardSpeed = v[2]; t.crouchForwardSprintSpeed = v[3];
        t.swimForwardSpeed = v[4]; t.swimForwardSprintSpeed = v[5];
        t.jumpForce = v[6]; t.maxUpwardsVelocity = v[7];
    }
}
