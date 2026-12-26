namespace Udu.Core.Tests;

public class ResultGroupTests
{
    [Fact]
    public void Every_result_has_one_group_and_the_most_urgent_comes_first()
    {
        Assert.True(HttpsLink.TryCreate("https://www.dell.com/", out var page));
        Assert.True(DriverVersion.TryParse("2.0", out var newer));
        CheckedPart[] parts =
        [
            Part("ok", new SourceAnswer.BuiltIntoWindows()),
            Part("current", new SourceAnswer.ExactDriver("Dell", newer, page, null, Installed: newer)),
            Part("none", new SourceAnswer.NothingOffered("Dell")),
            Part("final", new SourceAnswer.ProductPage("Dell", page, IsFinal: true)),
            Part("failed", new SourceAnswer.CheckFailed(CheckFailure.SourceUnreachable, "Dell")),
            Part("page", new SourceAnswer.ProductPage("Dell", page)),
            Part("update", new SourceAnswer.ExactDriver("Dell", newer, page, null)),
            Part("broken", new SourceAnswer.BuiltIntoWindows(), problem: 43),
            Part("missing", new SourceAnswer.NothingOffered("Dell"), problem: 28),
        ];

        var groups = ResultGroup.From(parts);

        Assert.Equal(Enum.GetValues<Attention>(), groups.Select(group => group.Attention));
        Assert.Equal(
            ["missing", "broken", "update", "page", "failed", "final", "none", "current", "ok"],
            groups.SelectMany(group => group.Parts.Select(part => part.Part.Name).Order()));
        Assert.All(groups, group => Assert.True(group.Heading.Length > 0 && group.Explanation.EndsWith('.')));
        Assert.Empty(ResultGroup.From([]));
    }

    private static CheckedPart Part(string name, SourceAnswer answer, int problem = 0)
    {
        Assert.True(DriverVersion.TryParse("1.0", out var version));
        var device = new Device(@"PCI\X\1", name, [], problem == 28 ? null : new(version, "Maker", null)) { ProblemCode = problem };
        return new(new PartToCheck(name, PartType.Audio, device, [device], null), DriverResult.From(device, answer), []);
    }
}
