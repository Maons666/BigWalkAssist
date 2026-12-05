#nullable enable
namespace BigWalk.Assist;

internal enum MarkerKind { Teammate, Reward, Progress, Pin, Collection, Key, KeyStation, KeySocket }

// Names are conservative translations of the game's save IDs, not inferred solutions.
internal static class MarkerCatalog
{
    internal static string RewardName(int id, bool variant = false) => RewardLabel(id) is string label
        ? label + (variant ? " · 挑战奖励" : " · 奖励")
        : (variant ? "挑战奖励" : "奖励点") + $" #{id}";

    private static string? RewardLabel(int id) => id switch
    {
        100 => "小屋协作", 101 => "高处按钮", 103 => "接球", 104 => "炮弹机关", 105 => "隐形墨水",
        106 => "陷阱房", 107 => "同步按钮（进阶）", 108 => "同步按钮（入门）", 109 => "圆环房", 110 => "地堡",
        111 => "高处插板", 112 => "入门插板", 113 => "障碍路线", 114 => "旋转木马", 115 => "坐标谜题",
        116 => "望远镜与箱子", 117 => "观察室", 118 => "窗户迷宫", 119 => "魔术机关", 120 => "按钮亭挑战",
        121 => "篮球", 122 => "演奏会", 123 => "室内旗语", 124 => "光学信号", 125 => "诗人与祭司",
        126 => "图块谜题", 127 => "记忆炸弹", 128 => "环形观察室", 129 => "五月柱", 130 => "蒙眼马戏",
        131 => "传信跑", 132 => "烫手山芋", 133 => "图块小偷", 134 => "比划猜谜房", 135 => "麦克风阵列",
        137 => "指向谜题", 138 => "坐标搬运", 139 => "找蛋", 140 => "柜台窗口", 141 => "信号旗",
        142 => "小屋协作（长程）", 143 => "面包屑环线", 144 => "侦察炸弹", 145 => "侦察图块", 146 => "侦察计数",
        147 => "百夫长歌曲", 148 => "音乐假日", 149 => "踢球坑", 150 => "歌手与选择者", 151 => "舞者与选择者",
        152 => "速度障碍路线", 153 => "蒙眼走台", 154 => "蒙眼鱼笼", 155 => "透视计数", 156 => "百夫长仪式",
        157 => "信号弹跑", 158 => "炮弹通勤", 159 => "诗人与教宗", 290 => "隐秘区域", _ => null
    };

    internal static string KeyName(int id) => id switch
    {
        300 => "红桥钥匙", 301 => "红区钥匙", 302 => "绿区钥匙", 303 => "蓝区钥匙",
        304 => "黄区钥匙", 305 => "终点钥匙", 306 => "额外区域钥匙", _ => "大型钥匙"
    };

    internal static string KeyBaseName(int home) => home switch
    {
        210 => "红桥钥匙机关", 220 => "地图房钥匙基座", 221 => "列车钥匙基座", 222 => "缆车钥匙基座",
        223 => "隧道钥匙基座", 224 => "终点钥匙基座", 225 => "离岛钥匙基座", _ => "钥匙基座"
    };
    internal static bool IsKeyBase(int home) => home == 210 || home >= 220 && home <= 225;
    internal static bool IsKeyGroup(int group) => group == 32 || group >= 35 && group <= 38;
    internal static string? CollectorGroup(string saveName)
    {
        if (!saveName.StartsWith("monoument", StringComparison.Ordinal)) return null;
        var slot = saveName.LastIndexOf("Slot", StringComparison.Ordinal);
        return slot > 0 ? saveName[..slot] : null;
    }
    internal static string Symbol(MarkerKind kind) => kind switch
    {
        MarkerKind.Teammate => "●", MarkerKind.Pin => "+", MarkerKind.Progress => "◇",
        MarkerKind.Collection => "台", MarkerKind.Key => "钥", MarkerKind.KeyStation => "剪", MarkerKind.KeySocket => "锁", _ => "◆"
    };
    internal static string Category(MarkerKind kind) => kind switch
    {
        MarkerKind.Reward => "奖励物 / 控制面板部件", MarkerKind.Progress => "进度计数机关",
        MarkerKind.Collection => "奖励收纳台 / 钥匙基座", MarkerKind.Key => "可移动钥匙",
        MarkerKind.KeyStation => "钥匙加工站", MarkerKind.KeySocket => "钥匙插槽 / 解锁目标",
        MarkerKind.Teammate => "队友", _ => "自定义标记"
    };
}
