using Udu.Core;

namespace Udu.Windows.Tests;

public sealed class SignatureTests : IDisposable
{
    private static readonly SignatureReader Reader = new();
    private static readonly string SignedProgram = Environment.ProcessPath is { } path && Path.GetFileName(path) == "dotnet.exe"
        ? path
        : Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? @"C:\Program Files\dotnet", "dotnet.exe");
    private readonly string _folder = Directory.CreateTempSubdirectory("udu").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Names_the_company_that_signed_a_program()
    {
        Assert.Equal("Microsoft Corporation", Reader.SignerOf(SignedProgram));

        // The download is held open like this while it is checked.
        using var held = new FileStream(SignedProgram, FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.Equal("Microsoft Corporation", Reader.SignerOf(SignedProgram));
    }

    [Fact]
    public void A_changed_unsigned_or_broken_program_has_no_signer()
    {
        var bytes = File.ReadAllBytes(SignedProgram);
        bytes[bytes.Length / 2] ^= 0xFF;
        var changed = Path.Combine(_folder, "changed.exe");
        File.WriteAllBytes(changed, bytes);
        var broken = Path.Combine(_folder, "broken.exe");
        File.WriteAllText(broken, "This is not a program.");

        Assert.Null(Reader.SignerOf(changed));
        Assert.Null(Reader.SignerOf(broken));
        Assert.Null(Reader.SignerOf(typeof(SignatureTests).Assembly.Location));
        Assert.Null(Reader.SignerOf(Path.Combine(_folder, "missing.exe")));
    }

    /// <summary>Downloads real drivers and checks them. It opens none of them.</summary>
    [Theory]
    [InlineData("Dell", "https://downloads.dell.com/FOLDER06688861M/5/Intel-Dynamic-Tuning-Driver_45VTM_WIN64_8.7.10401.16510_A08_02.EXE", "a9bc4512b8f691d1fabc8861046b9f02c2f85dcf50414c6cac0434fa76c4736f", 20152368)]
    [InlineData("Lenovo", "https://download.lenovo.com/pccbbs/mobiles/n3ali04w.exe", "7B523EA91EF8B959EEE41ABD621E04BF1306BE8B26B5AEF05639F9382BAF0C9C", 1418000)]
    public async Task Real_drivers_pass_every_check(string maker, string address, string sha256, long size)
    {
        Assert.True(HttpsLink.TryCreate(address, out var link));
        Assert.True(InstallerFile.TryCreate(ManufacturerList.Default.ByName(maker)!, link, sha256, size, out var file));
        using var client = new OfficialSiteClient();

        using var installer = await new DriverDownload(client, Reader, _folder).RunAsync(file);

        Assert.Equal(size, new FileInfo(installer.Path).Length);
        Assert.Throws<IOException>(() => File.AppendAllText(installer.Path, "changed"));
    }

    [Fact]
    public void Finds_the_download_folder() => Assert.True(Path.IsPathFullyQualified(DownloadFolder.Find()));
}
