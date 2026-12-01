using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>
/// 展示模板记录面收口（Batch 5）：Describe 词表与回原词、TemplateParameter 默认值、
/// TemplateCompatibility Yes/No、模板注册表基本盘面（含 RequiresProgress 两向）。
/// I18N-SETTINGS-1 批 5a：Name/Desc 改按 Id 取词的计算属性（不进记录身份）、Label→LabelKey+Label 计算属性；
/// 中文句断言锁 zh 态（与 UiStrings 同集合串行）。
/// </summary>
[Collection("UiStrings")]
public sealed class DisplayTemplateRecordEdgeTests : IDisposable
{
    public DisplayTemplateRecordEdgeTests() => UiStrings.SetLanguage("zh");

    public void Dispose() => UiStrings.SetLanguage("en");

    [Fact]
    public void Describe_KnownKind_IsLocalized_Unknown_Passthrough()
    {
        Assert.Equal("百分比", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Progress));
        Assert.Equal("ring", DisplayTemplateKinds.Describe("ring"));
        Assert.Equal("size", DisplayTemplateKinds.Describe("size"));
        UiStrings.SetLanguage("en");
        Assert.Equal("percentage", DisplayTemplateKinds.Describe(DisplayTemplateKinds.Progress));
        Assert.Equal("bogus", DisplayTemplateKinds.Describe("bogus"));
    }

    [Fact]
    public void TemplateParameter_Defaults_AreZeroToOne()
    {
        var p = new TemplateParameter("k", "label", "text", "default");
        Assert.Equal("k", p.Key);
        Assert.Equal("label", p.LabelKey);
        Assert.Equal("label", p.Label); // 未登记 display.param.* 键退键本身
        Assert.Equal(0, p.Min, 6);
        Assert.Equal(1, p.Max, 6);
    }

    [Fact]
    public void Compatibility_YesAndNo_AreStable()
    {
        Assert.True(TemplateCompatibility.Yes.Ok);
        Assert.Null(TemplateCompatibility.Yes.Reason);
        var no = TemplateCompatibility.No("needs progress");
        Assert.False(no.Ok);
        Assert.Equal("needs progress", no.Reason);
    }

    [Fact]
    public void Registry_ContainsTemplates_BothProgressFlavors()
    {
        Assert.NotEmpty(DisplayTemplates.All);
        Assert.Contains(DisplayTemplates.All, t => t.RequiresProgress);
        Assert.Contains(DisplayTemplates.All, t => !t.RequiresProgress);
    }

    // ---- 收口：记录面合成成员（TemplateParameter Default / DisplayTemplate Requires→MinTileHeight）----

    [Fact]
    public void TemplateParameter_RecordSurface_EqualityWalksThroughDefault()
    {
        // 合成 Equals 逐字段比：前 3 字段（Key/LabelKey/Kind）相等才走到 Default，不同 → 判不等
        var p1 = new TemplateParameter("k", "label", "slider", "d1", 40, 320);
        var p2 = new TemplateParameter("k", "label", "slider", "d2", 40, 320);

        Assert.NotEqual(p1, p2);
        Assert.False(p1 == p2);
        Assert.True(p1 != p2);
        Assert.False(p1.Equals(null));
        Assert.Equal(p1, p1 with { });                       // with 克隆值相等（合成克隆 + Equals）
        Assert.Equal(p1.GetHashCode(), (p1 with { }).GetHashCode()); // 合成 GetHashCode：值相等 → 哈希一致

        var (key, labelKey, kind, defaultValue, min, max) = p1; // 合成 Deconstruct
        Assert.Equal(("k", "label", "slider", "d1", 40d, 320d), (key, labelKey, kind, defaultValue, min, max));
        Assert.Contains("d1", p1.ToString());                 // PrintMembers
    }

    [Fact]
    public void DisplayTemplate_RecordSurface_EqualityWalksRequiresThenMinHeight()
    {
        // 批 5a 后 Name/Desc 是按 Id 取词的计算属性，不进记录身份；合成 Equals 逐字段比：
        // Id 相等 → Requires → Parameters → MinTileHeightDips → Builder，不同即判不等
        ComponentDescriptor Leaf() => new() { Type = "text" };
        var emptyParams = new Dictionary<string, TemplateParameter>();
        var t1 = new DisplayTemplates.DisplayTemplate("x", DisplayTemplateKinds.None, emptyParams, 32, _ => Leaf());
        var t2 = new DisplayTemplates.DisplayTemplate("x", DisplayTemplateKinds.ProgressOnly, emptyParams, 32, _ => Leaf());
        var t3 = new DisplayTemplates.DisplayTemplate("x", DisplayTemplateKinds.None, emptyParams, 60, _ => Leaf());

        Assert.NotEqual(t1, t2); // Id 相等 → Requires 不同即判不等
        Assert.NotEqual(t1, t3); // Id/Requires 相等 → MinTileHeightDips 不同即判不等
        Assert.Equal(t1, t1 with { });
        Assert.Equal(t1.GetHashCode(), (t1 with { }).GetHashCode());

        var (id, requires, parameters, minHeight, builder) = t1; // 合成 Deconstruct
        Assert.Equal("x", id);
        Assert.Same(DisplayTemplateKinds.None, requires);
        Assert.Same(emptyParams, parameters);
        Assert.Equal(32d, minHeight);
        Assert.NotNull(builder);
        Assert.Equal("text", builder(null)!.Type); // Builder 透传可用
        Assert.Contains("x", t1.ToString());        // PrintMembers
        Assert.Equal("x", t1.Name);                 // 未登记 Id：Name/Desc 退 Id 本身（不漏 display.template. 键名）
        Assert.Equal("x", t1.Desc);
        Assert.Equal("横条", DisplayTemplates.All.First(t => t.Id == "bar").Name); // 登记 Id 按 zh 态取词
    }
}
