using System.Text;
using Android.Security.Keystore;
using Gheychi.Core.Integrations;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace Gheychi.App.Integrations;

internal sealed class AndroidCredentials : ISecureCredentialStore
{
    private const string Alias = "plus.openrouter";
    private static string FileName => Path.Combine(Platform.AppContext.NoBackupFilesDir!.AbsolutePath, Alias);

    private static IKey Key()
    {
        using var store = KeyStore.GetInstance("AndroidKeyStore")!;
        store.Load(null);
        if (store.GetKey(Alias, null) is { } key) return key;
        using var generator = KeyGenerator.GetInstance("AES", "AndroidKeyStore")!;
        using var spec = new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes("GCM")!.SetEncryptionPaddings("NoPadding")!.Build();
        generator.Init(spec);
        return generator.GenerateKey()!;
    }

    public string? Read()
    {
        if (!File.Exists(FileName)) return null;
        var data = File.ReadAllBytes(FileName);
        using var cipher = Cipher.GetInstance("AES/GCM/NoPadding")!;
        cipher.Init(CipherMode.DecryptMode, Key(), new GCMParameterSpec(128, data[..12]));
        return Encoding.UTF8.GetString(cipher.DoFinal(data[12..])!);
    }

    public void Store(string? key)
    {
        if (key == null) { File.Delete(FileName); return; }
        using var cipher = Cipher.GetInstance("AES/GCM/NoPadding")!;
        cipher.Init(CipherMode.EncryptMode, Key());
        var encrypted = cipher.DoFinal(Encoding.UTF8.GetBytes(key))!;
        File.WriteAllBytes(FileName + ".tmp", [.. cipher.GetIV()!, .. encrypted]);
        File.Move(FileName + ".tmp", FileName, true);
    }
}
