using System.ComponentModel;
using Udu.Core;

namespace Udu.App.Tests;

public class MainViewModelTests
{
    [Fact]
    public async Task One_check_gives_grouped_results()
    {
        var model = Samples.Model();

        await model.CheckAsync();

        Assert.False(model.IsBusy);
        Assert.Equal("Dell Inc. XPS 15 9520", model.Computer);
        Assert.StartsWith("8 parts checked: 2 need attention, 1 has a newer driver", model.Status, StringComparison.Ordinal);
        Assert.Equal("No driver installed (1)", model.Groups[0].Heading);
        Assert.Equal("Not working (1)", model.Groups[1].Heading);
        Assert.DoesNotContain(model.Groups, group => group.Heading.StartsWith("Nothing to do", StringComparison.Ordinal));

        model.ShowAll = true;
        Assert.StartsWith("Nothing to do", model.Groups[^1].Heading, StringComparison.Ordinal);
        Assert.Equal(8, model.Groups.Sum(group => group.Parts.Count));
        Assert.Equal("Also show the 1 part that needs nothing", model.ShowAllText);
    }

    [Fact]
    public async Task Every_link_shows_where_it_goes()
    {
        var model = Samples.Model();
        model.ShowAll = true;
        await model.CheckAsync();

        var links = model.Groups.SelectMany(group => group.Parts).SelectMany(part => part.Links.Concat(part.MoreLinks)).ToList();

        Assert.NotEmpty(links);
        Assert.All(links, link =>
        {
            Assert.StartsWith("https://", link.Address, StringComparison.Ordinal);
            Assert.EndsWith(" " + link.Link.Uri.IdnHost, link.Text.TrimEnd(')').Replace('(', ' '), StringComparison.Ordinal);
            Assert.StartsWith(link.Text + " for ", link.FullText, StringComparison.Ordinal);
        });
        Assert.Contains(links, link => link.Text == "Download now from downloads.dell.com");
    }

    [Fact]
    public async Task Problems_are_explained_and_the_check_can_be_run_again()
    {
        var fails = true;
        var model = Samples.Model(() => fails ? throw new Win32Exception("No device list.") : Samples.Scan);

        await model.CheckAsync();
        Assert.Equal("The check did not finish: No device list.", model.Status);
        Assert.False(model.HasResults);
        Assert.True(model.CheckCommand.CanExecute(null));

        fails = false;
        await model.CheckAsync();
        Assert.True(model.HasResults);

        fails = true;
        await model.CheckAsync();
        Assert.EndsWith("The results below are from the last check.", model.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_check_can_be_stopped_and_not_started_twice()
    {
        MainViewModel? model = null;
        var scans = 0;
        model = Samples.Model(
            () =>
            {
                scans++;
                return Samples.Scan;
            },
            question =>
            {
                Assert.False(model!.CheckCommand.CanExecute(null));
                Assert.True(model.CheckAsync().IsCompleted);
                model.StopCommand.Execute(null);
                return Samples.Answer(question);
            });

        await model.CheckAsync();

        Assert.Equal("Stopped.", model.Status);
        Assert.False(model.IsBusy);
        Assert.Equal(1, scans);
    }

    [Fact]
    public async Task A_pc_without_a_name_or_problems_is_described()
    {
        var model = Samples.Model(() => new HardwareScan(new ComputerInfo(), []));
        await model.CheckAsync();
        Assert.Equal("This PC", model.Computer);
        Assert.Equal("0 parts checked. No problems or known updates were found.", model.Status);

        model = Samples.Model(() => new HardwareScan(new ComputerInfo { BoardMaker = "ASRock", BoardModel = "Z690 Extreme" }, []));
        await model.CheckAsync();
        Assert.Equal("PC with the motherboard ASRock Z690 Extreme", model.Computer);
    }
}
