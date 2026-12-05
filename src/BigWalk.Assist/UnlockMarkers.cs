using UnityEngine;

namespace BigWalk.Assist;

// Read-only adapters for the separate key/unlock system. RewardGourd and
// ProgressTracker do not describe the plinths, cutters or final locks.
internal sealed class UnlockMarkers
{
    private PropHome[] _homes = Array.Empty<PropHome>();
    private KeyBlank[] _keys = Array.Empty<KeyBlank>();
    private UnlockTrailStation[] _stations = Array.Empty<UnlockTrailStation>();
    private UnlockTrail[] _trails = Array.Empty<UnlockTrail>();
    private PeckSwitch[] _switches = Array.Empty<PeckSwitch>();
    private static readonly Color Amber = new(1f, 0.85f, 0.35f);
    private static readonly Color Blue = new(0.4f, 0.75f, 1f);

    internal void Scan()
    {
        _homes = Resources.FindObjectsOfTypeAll<PropHome>().Where(InScene).Where(h => !h.isInventory && !h.parentCharacter &&
            (MarkerCatalog.IsKeyBase((int)h.saveableHomeName) || MarkerCatalog.IsKeyGroup((int)h.pinGroup) || MarkerCatalog.CollectorGroup(h.saveableHomeName.ToString()) != null)).ToArray();
        _keys = Resources.FindObjectsOfTypeAll<KeyBlank>().Where(InScene).ToArray();
        _stations = Resources.FindObjectsOfTypeAll<UnlockTrailStation>().Where(InScene).ToArray();
        _trails = Resources.FindObjectsOfTypeAll<UnlockTrail>().Where(InScene).ToArray();
        _switches = Resources.FindObjectsOfTypeAll<PeckSwitch>().Where(InScene).Where(s => s.needsKey && MarkerCatalog.IsKeyGroup((int)s.keyType)).ToArray();
    }

    internal List<Marker> Read()
    {
        var result = new List<Marker>();
        var homes = _homes.Where(Active).ToArray();
        var bases = homes.Where(h => MarkerCatalog.IsKeyBase((int)h.saveableHomeName)).ToArray();
        var representedHomes = new HashSet<int>();
        foreach (var group in homes.Where(h => MarkerCatalog.CollectorGroup(h.saveableHomeName.ToString()) != null)
            .GroupBy(h => MarkerCatalog.CollectorGroup(h.saveableHomeName.ToString())!))
        {
            var slots = group.ToArray(); var position = Vector3.zero; var occupied = 0;
            foreach (var home in slots) { position += home.transform.position; if (home.pinnedProp) occupied++; representedHomes.Add(home.GetInstanceID()); }
            position /= slots.Length;
            var plinth = bases.OrderBy(h => (h.transform.position - position).sqrMagnitude).FirstOrDefault();
            if (plinth && (plinth!.transform.position - position).sqrMagnitude > 144) plinth = null;
            var name = group.Key == "monoumentIntro" ? "红桥奖励收纳台" : "奖励收纳台";
            var detail = $"奖励插槽 {occupied}/{slots.Length}";
            if (plinth)
            {
                name = MarkerCatalog.KeyBaseName((int)plinth!.saveableHomeName); position = plinth.transform.position;
                representedHomes.Add(plinth.GetInstanceID());
                detail += plinth.pinnedProp ? " · 基座上有钥匙" : " · 基座上未见钥匙";
            }
            result.Add(New("collection:" + group.Key, name, detail, "放入谜题奖励部件的收纳装置。插槽占用和钥匙是否在场分别显示，未见钥匙不等于已完成。", position, MarkerKind.Collection, Amber));
        }
        foreach (var home in bases)
        {
            if (representedHomes.Contains(home.GetInstanceID())) continue;
            representedHomes.Add(home.GetInstanceID());
            result.Add(New("key-base:" + home.GetInstanceID(), MarkerCatalog.KeyBaseName((int)home.saveableHomeName),
                home.pinnedProp ? "基座上有钥匙" : "基座上未见钥匙", "大型钥匙的释放基座。钥匙可能尚未释放，或已被玩家带走。", home.transform.position, MarkerKind.Collection, Amber));
        }
        foreach (var station in _stations.Where(Active))
        {
            var home = station.cuttingHome;
            if (home) representedHomes.Add(home.GetInstanceID());
            var position = station.cuttingPositioner ? station.cuttingPositioner.position : home ? home.transform.position : station.transform.position;
            result.Add(New("key-station:" + station.GetInstanceID(), $"钥匙加工站 {station.stationIndex + 1}",
                home && home.pinnedProp ? "加工槽中有物品" : "加工槽空置", "用于切削大型钥匙；不同加工站对应钥匙的不同部分。", position, MarkerKind.KeyStation, Blue));
        }
        foreach (var home in homes)
        {
            if (representedHomes.Contains(home.GetInstanceID()) || !MarkerCatalog.IsKeyGroup((int)home.pinGroup)) continue;
            result.Add(New("key-socket:" + home.GetInstanceID(), "钥匙插槽", home.pinnedProp ? "插槽已放入物品" : "等待对应钥匙",
                "接受大型钥匙的插槽。具体控制的门或桥以现场装置为准。", home.transform.position, MarkerKind.KeySocket, Blue));
        }
        foreach (var action in _switches.Where(Active))
        {
            var point = action.customCrosshairPoint ? action.customCrosshairPoint.position : action.transform.position;
            if (NearSocket(result, point)) continue;
            result.Add(New("key-switch:" + action.GetInstanceID(), "钥匙解锁机关", "需要对应钥匙",
                "需要使用大型钥匙触发的机关；此处没有直接推断其开关状态。", point, MarkerKind.KeySocket, Blue));
        }
        foreach (var trail in _trails.Where(Active))
        {
            if (!trail.finalTarget || NearSocket(result, trail.finalTarget.position)) continue;
            result.Add(New("key-target:" + trail.GetInstanceID(), "钥匙路线终点", "解锁目标",
                "游戏钥匙加工路线的最终目标。具体门或桥以现场装置为准。", trail.finalTarget.position, MarkerKind.KeySocket, Blue));
        }
        foreach (var key in _keys.Where(Active))
        {
            if (!key.prop || key.netId == 0) continue;
            var total = key.cuts?.Count ?? 0; var cut = 0;
            for (var i = 0; i < total; i++) if (key.cuts![i]) cut++;
            var complete = key.startFinished || MarkerCatalog.IsKeyGroup((int)key.finishedPropGroup) && key.prop.propGroups != null && key.prop.propGroups.Contains(key.finishedPropGroup);
            var detail = complete ? "已加工完成" : total > 0 ? $"已加工 {cut}/{total} 段" : "加工状态未知";
            var position = key.prop.kernal ? key.prop.kernal.position : key.transform.position;
            result.Add(New("key:" + key.netId, MarkerCatalog.KeyName((int)key.prop.saveablePropName), detail,
                "可拾取并搬运的大型钥匙；标记跟随钥匙的当前位置，不代表固定机关的位置。", position, MarkerKind.Key, Amber));
        }
        return result;
    }

    private static bool NearSocket(List<Marker> markers, Vector3 point) => markers.Any(m => m.Kind == MarkerKind.KeySocket && (m.Position - point).sqrMagnitude < 4);
    private static Marker New(string id, string name, string detail, string description, Vector3 position, MarkerKind kind, Color color)
        => new() { Id=id, Name=name, Detail=detail, Description=description, Position=position, Kind=kind, Color=color };
    private static bool InScene(Component c) => c && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded;
    private static bool Active(Component c) => c && c.gameObject.activeInHierarchy;
    internal void Reset()
    { _homes=Array.Empty<PropHome>(); _keys=Array.Empty<KeyBlank>(); _stations=Array.Empty<UnlockTrailStation>(); _trails=Array.Empty<UnlockTrail>(); _switches=Array.Empty<PeckSwitch>(); }
}
