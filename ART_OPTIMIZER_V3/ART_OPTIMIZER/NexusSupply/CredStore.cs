using System.Runtime.InteropServices;
using System.Text;

namespace NexusSupply;

// Gerenciador de Credenciais do Windows (Credential Manager).
// O Windows guarda o segredo criptografado (DPAPI) para o SEU usuário do Windows:
// nada vai para arquivo em texto puro e nada sai do computador.
internal static class CredStore
{
    private const uint CredTypeGeneric = 1;
    private const uint PersistLocalMachine = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string TargetAlias;
        public string UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref CREDENTIAL credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);

    /// <summary>Grava (ou substitui) o segredo. Retorna false se o Windows recusar.</summary>
    public static bool Save(string target, string user, string secret)
    {
        byte[] blob = Encoding.Unicode.GetBytes(secret ?? "");
        if (blob.Length == 0 || blob.Length > 2560) { Array.Clear(blob); return false; }
        IntPtr ptr = Marshal.AllocHGlobal(blob.Length);
        try
        {
            Marshal.Copy(blob, 0, ptr, blob.Length);
            var cred = new CREDENTIAL
            {
                Type = CredTypeGeneric,
                TargetName = target,
                UserName = user ?? "",
                CredentialBlobSize = (uint)blob.Length,
                CredentialBlob = ptr,
                Persist = PersistLocalMachine
            };
            return CredWrite(ref cred, 0);
        }
        catch (Exception) { return false; }
        finally
        {
            Marshal.Copy(new byte[blob.Length], 0, ptr, blob.Length); // apaga da memória
            Marshal.FreeHGlobal(ptr);
            Array.Clear(blob);
        }
    }

    /// <summary>Lê o segredo guardado. Retorna false se não existir.</summary>
    public static bool Load(string target, out string user, out string secret)
    {
        user = ""; secret = "";
        IntPtr ptr = IntPtr.Zero;
        try
        {
            if (!CredRead(target, CredTypeGeneric, 0, out ptr) || ptr == IntPtr.Zero) return false;
            var cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
            if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0) return false;
            byte[] blob = new byte[cred.CredentialBlobSize];
            Marshal.Copy(cred.CredentialBlob, blob, 0, blob.Length);
            secret = Encoding.Unicode.GetString(blob);
            Array.Clear(blob);
            user = cred.UserName ?? "";
            return true;
        }
        catch (Exception) { return false; }
        finally { if (ptr != IntPtr.Zero) CredFree(ptr); }
    }

    public static void Delete(string target)
    {
        try { CredDelete(target, CredTypeGeneric, 0); }
        catch (Exception) { }
    }
}
