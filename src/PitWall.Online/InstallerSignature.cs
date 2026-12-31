using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PitWall.Online;

/// <summary>
/// Assinatura de código (Authenticode) do instalador baixado, camada extra por cima da assinatura Ed25519 do projeto
/// (<see cref="InstallerEd25519"/>), que vale sempre. Um app assinado só roda um instalador com assinatura válida do
/// mesmo editor; um build sem certificado (desenvolvimento, ou antes de haver um) pula esta camada e fica com o SHA-256
/// e o Ed25519. A conferência não usa a internet (sem consulta de revogação).
/// </summary>
public static class InstallerSignature
{
    public static bool IsAcceptable(string installer, string currentExe)
    {
        var mine = Publisher(currentExe);
        return mine is null || (IsValid(installer) && Publisher(installer) == mine);
    }

    /// <summary>O "Subject" do certificado que assinou o arquivo, ou nulo sem assinatura embutida.</summary>
    public static string? Publisher(string path)
    {
        try
        {
            // Obsoleto no .NET 9+, mas é o único jeito de ler o certificado de um .exe assinado (o X509CertificateLoader
            // não lê Authenticode); continua funcionando no Windows.
#pragma warning disable SYSLIB0057
            using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            return certificate.Subject;
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>WinVerifyTrust: a assinatura confere com o conteúdo e a cadeia termina numa raiz confiável do Windows.</summary>
    public static bool IsValid(string path)
    {
        var file = new FileInfoStruct
        {
            Size = (uint)Marshal.SizeOf<FileInfoStruct>(),
            FilePath = path,
        };
        var filePointer = Marshal.AllocHGlobal(Marshal.SizeOf<FileInfoStruct>());
        try
        {
            Marshal.StructureToPtr(file, filePointer, false);
            var data = new TrustData
            {
                Size = (uint)Marshal.SizeOf<TrustData>(),
                UiChoice = 2, // WTD_UI_NONE
                RevocationChecks = 0, // WTD_REVOKE_NONE
                UnionChoice = 1, // WTD_CHOICE_FILE
                File = filePointer,
                ProviderFlags = 0x1000, // WTD_CACHE_ONLY_URL_RETRIEVAL: nada de rede
            };
            var action = GenericVerifyV2;
            return WinVerifyTrust(IntPtr.Zero, ref action, ref data) == 0;
        }
        finally
        {
            Marshal.DestroyStructure<FileInfoStruct>(filePointer);
            Marshal.FreeHGlobal(filePointer);
        }
    }

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfoStruct
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }
}
