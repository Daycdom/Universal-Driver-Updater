using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Udu.Core;

namespace Udu.Windows;

/// <summary>Asks Windows whether a program's digital signature is valid, and who made it.</summary>
public sealed partial class SignatureReader : ISignatureReader
{
    private const string Organization = "2.5.4.10";

    /// <inheritdoc />
    public unsafe string? SignerOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        fixed (char* name = path)
        {
            var file = new FileToCheck { Size = (uint)sizeof(FileToCheck), Path = name };
            var data = new TrustData
            {
                Size = (uint)sizeof(TrustData),
                UserInterface = 2, // None.
                Revocation = 1, // The whole chain, so a withdrawn certificate counts as invalid.
                Union = 1, // A file.
                File = &file,
                StateAction = 1, // Verify, and keep the result until it is closed below.
                Flags = 0x80 | 0x2000, // Without the root, which has no revocation list, and without the broken MD2 and MD4.
            };
            var verify = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            try
            {
                return WinVerifyTrust(-1, verify, ref data) == 0 ? Signer(data.State) : null;
            }
            finally
            {
                data.StateAction = 2;
                _ = WinVerifyTrust(-1, verify, ref data);
            }
        }
    }

    // The certificate comes from the same check, so it is certain to be the one that was found valid.
    private static unsafe string? Signer(nint state)
    {
        var checkedData = WTHelperProvDataFromStateData(state);
        var signer = checkedData == 0 ? 0 : WTHelperGetProvSignerFromChain(checkedData, 0, 0, 0);
        var certificate = signer == 0 ? null : WTHelperGetProvCertFromChain(signer, 0);
        if (certificate is null || certificate->Context == 0)
        {
            return null;
        }

        using var copy = new X509Certificate2(certificate->Context);
        return copy.SubjectName.EnumerateRelativeDistinguishedNames()
            .Where(part => !part.HasMultipleElements && part.GetSingleElementType().Value == Organization)
            .Select(part => part.GetSingleElementValue())
            .FirstOrDefault();
    }

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int WinVerifyTrust(nint window, in Guid action, ref TrustData data);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint WTHelperProvDataFromStateData(nint state);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint WTHelperGetProvSignerFromChain(nint data, uint signer, int isCounterSigner, uint counterSigner);

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial CheckedCertificate* WTHelperGetProvCertFromChain(nint signer, uint certificate);

    // WINTRUST_FILE_INFO
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct FileToCheck
    {
        public uint Size;
        public char* Path;
        public nint Handle;
        public nint KnownSubject;
    }

    // WINTRUST_DATA
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct TrustData
    {
        public uint Size;
        public nint PolicyData;
        public nint SipData;
        public uint UserInterface;
        public uint Revocation;
        public uint Union;
        public FileToCheck* File;
        public uint StateAction;
        public nint State;
        public nint Url;
        public uint Flags;
        public uint Context;
        public nint SignatureSettings;
    }

    // The start of CRYPT_PROVIDER_CERT
    [StructLayout(LayoutKind.Sequential)]
    private struct CheckedCertificate
    {
        public uint Size;
        public nint Context;
    }
}
