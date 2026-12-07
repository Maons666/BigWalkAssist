using UnityEngine;
using Object = UnityEngine.Object;

namespace BigWalk.Assist;

// Copies only the original pointer's visual child. No Prop, NetworkIdentity,
// PeckSwitch, save identity or rigidbody is copied from its scene root.
internal sealed class LaserVisual : IDisposable
{
    private GameObject? _root;
    private BeamCaster? _beam;
    private Quaternion _aimOffset;
    internal bool Active => _root && _root!.activeSelf;
    internal GameObject? Root => _root;

    internal static Prop? FindTemplate()
    {
        foreach (var prop in Resources.FindObjectsOfTypeAll<Prop>())
        {
            if (!prop || !prop.kernal || !prop.gameObject.scene.IsValid() || !prop.gameObject.scene.isLoaded ||
                !prop.name.StartsWith("LaserProp", StringComparison.Ordinal)) continue;
            var scripts = prop.kernal.GetComponentsInChildren<MonoBehaviour>(true);
            if (scripts.Length > 0 && scripts.All(s => s && s.TryCast<BeamCaster>() != null)) return prop;
        }
        return null;
    }

    internal void Create(Prop template)
    {
        Dispose();
        try
        {
            _root = new GameObject("BigWalkAssist.PocketLaser");
            _root.hideFlags = HideFlags.DontSave;
            _root.SetActive(false);
            var model = Object.Instantiate(template.kernal.gameObject, _root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (model.GetComponentsInChildren<Prop>(true).Length != 0 || model.GetComponentsInChildren<Rigidbody>(true).Length != 0 ||
                model.GetComponentsInChildren<Mirror.NetworkIdentity>(true).Length != 0)
                throw new InvalidOperationException("Unexpected gameplay component inside laser visual.");
            var beams = model.GetComponentsInChildren<BeamCaster>(true);
            if (beams.Length != 1) throw new InvalidOperationException("Expected one original laser beam.");
            _beam = beams[0];
            // Original LaserProp instances intentionally have no hit-marker
            // transform; BeamCaster still renders the ray by scaling its beam.
            if (_beam.placeAtHit && !_beam.placeAtHit.IsChildOf(_root.transform))
                throw new InvalidOperationException("Laser endpoint points outside the owned visual.");
            _beam.enabled = true;
            _beam.gameObject.SetActive(true);
            _aimOffset = Quaternion.Inverse(Quaternion.Inverse(_root.transform.rotation) * _beam.transform.rotation);
            model.SetActive(true);
            _root.SetActive(true);
        }
        catch { Dispose(); throw; }
    }

    internal void Aim(Vector3 position, Vector3 target)
    {
        if (!_root || !_beam) return;
        var direction = target - position;
        if (direction.sqrMagnitude < 0.001f) return;
        _root!.transform.position = position;
        _root.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up) * _aimOffset;
    }

    public void Dispose()
    {
        if (_root) { _root!.SetActive(false); Object.Destroy(_root); }
        _root = null; _beam = null;
    }
}
