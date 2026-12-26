using System.Net;
using System.Security.Cryptography;

namespace Udu.Core.Tests;

public sealed class DriverDownloadTests : IDisposable
{
    private static readonly Manufacturer Dell = ManufacturerList.Default.ByName("Dell")!;
    private static readonly byte[] Content = [.. Enumerable.Range(0, 300_000).Select(i => (byte)i)];
    private static readonly string Sha256 = Convert.ToHexString(SHA256.HashData(Content));
    private readonly string _folder = Directory.CreateTempSubdirectory("udu").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("Dell Inc")]
    [InlineData("Dell Technologies Inc.")]
    public async Task A_good_file_is_kept_in_a_folder_of_its_own(string signer)
    {
        var steps = new List<double>();

        using var installer = await RunAsync(File(), Sends(Content), signer, new Steps(steps));

        Assert.Equal(Content, await System.IO.File.ReadAllBytesAsync(installer.Path));
        Assert.Equal("driver.exe", Path.GetFileName(installer.Path));
        Assert.Equal([installer.Path], Directory.GetFiles(Path.GetDirectoryName(installer.Path)!));
        Assert.Equal(1, steps[^1]);
        Assert.Equal(steps.Order(), steps);
    }

    [Fact]
    public async Task A_file_that_is_not_what_the_maker_published_is_deleted()
    {
        byte[] changed = [.. Content[..^1], 0xFF];
        byte[] longer = [.. Content, 0];

        await Fails<UnsafeDownloadException>(File(), Sends(changed), "Dell Inc");
        await Fails<UnsafeDownloadException>(File(), Sends(longer), "Dell Inc");
    }

    [Theory]
    [InlineData(null, "no valid digital signature")]
    [InlineData("Lenovo", "signed by Lenovo, not by Dell")]
    [InlineData("Dell Inc Fake", "signed by Dell Inc Fake")]
    public async Task A_file_without_the_makers_signature_is_deleted(string? signer, string reason)
    {
        var problem = await Fails<UnsafeDownloadException>(File(), Sends(Content), signer);

        Assert.Contains(reason, problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_download_that_breaks_off_leaves_nothing()
    {
        await Fails<IOException>(File(), Sends(Content[..1000]), "Dell Inc");
        await Fails<HttpRequestException>(File(), _ => new(HttpStatusCode.NotFound), "Dell Inc");
        await Fails<IOException>(File(), _ => new() { Content = new StreamContent(new Silence()) }, "Dell Inc");
    }

    [Theory]
    [InlineData("https://dell.example/driver.exe")]
    [InlineData("http://downloads.dell.com/driver.exe")]
    public async Task A_redirect_away_from_the_maker_is_blocked(string target) =>
        await Fails<UnofficialLinkException>(
            File(), _ => new(HttpStatusCode.Redirect) { Headers = { Location = new Uri(target) } }, "Dell Inc");

    [Fact]
    public async Task A_stopped_download_leaves_nothing()
    {
        using var stop = new CancellationTokenSource();
        var download = new DriverDownload(new OfficialSiteClient(new Site(Sends(Content))), new Signer("Dell Inc"), _folder);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => download.RunAsync(File(), new Stopper(stop), stop.Token));

        Assert.Empty(Directory.GetFileSystemEntries(_folder));
    }

    [Theory]
    [InlineData("https://downloads.dell.com/a/driver.exe", true)]
    [InlineData("https://downloads.dell.com/a/driver.EXE?x=1", true)]
    [InlineData("https://downloads.dell.com/a/driver.msi", false)]
    [InlineData("https://downloads.dell.com/a/..%5Cdriver.exe", false)]
    [InlineData("https://downloads.dell.com/a/driver.exe:x.exe", false)]
    [InlineData("https://downloads.dell.com/a/.exe", false)]
    [InlineData("https://downloads.dell.com/", false)]
    [InlineData("https://dell.example/driver.exe", false)]
    public void Only_a_plain_program_from_the_makers_site_can_be_downloaded(string address, bool isGood)
    {
        Assert.True(HttpsLink.TryCreate(address, out var link));

        Assert.Equal(isGood, InstallerFile.TryCreate(Dell, link, Sha256, 10, out _));
    }

    [Fact]
    public void Without_a_way_to_check_the_file_it_is_not_offered()
    {
        Assert.True(HttpsLink.TryCreate("https://downloads.dell.com/driver.exe", out var link));
        Assert.True(HttpsLink.TryCreate("https://ftp.hp.com/driver.exe", out var other));

        Assert.False(InstallerFile.TryCreate(Dell, link, null, 10, out _));
        Assert.False(InstallerFile.TryCreate(Dell, link, "ABC", 10, out _));
        Assert.False(InstallerFile.TryCreate(Dell, link, Sha256, 0, out _));
        Assert.False(InstallerFile.TryCreate(ManufacturerList.Default.ByName("HP")!, other, Sha256, 10, out _));
    }

    private static InstallerFile File()
    {
        Assert.True(HttpsLink.TryCreate("https://downloads.dell.com/a/driver.exe", out var link));
        Assert.True(InstallerFile.TryCreate(Dell, link, Sha256, Content.Length, out var file));
        return file;
    }

    private static Func<HttpRequestMessage, HttpResponseMessage> Sends(byte[] content) =>
        _ => new() { Content = new ByteArrayContent(content) };

    private async Task<T> Fails<T>(InstallerFile file, Func<HttpRequestMessage, HttpResponseMessage> answer, string? signer)
        where T : Exception
    {
        var problem = await Assert.ThrowsAsync<T>(() => RunAsync(file, answer, signer));
        Assert.Empty(Directory.GetFileSystemEntries(_folder));
        return problem;
    }

    private async Task<CheckedInstaller> RunAsync(
        InstallerFile file, Func<HttpRequestMessage, HttpResponseMessage> answer, string? signer, IProgress<double>? progress = null)
    {
        using var client = new OfficialSiteClient(new Site(answer));
        return await new DriverDownload(client, new Signer(signer), _folder) { Patience = TimeSpan.FromSeconds(1) }
            .RunAsync(file, progress);
    }

    private sealed class Signer(string? name) : ISignatureReader
    {
        public string? SignerOf(string path) => name;
    }

    private sealed class Steps(List<double> all) : IProgress<double>
    {
        public void Report(double value) => all.Add(value);
    }

    private sealed class Stopper(CancellationTokenSource stop) : IProgress<double>
    {
        public void Report(double value) => stop.Cancel();
    }

    private sealed class Site(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }

    /// <summary>A connection that stays open and sends nothing.</summary>
    private sealed class Silence : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
