using System.Text;
using Android.Content;
using Android.OS;
using Android.Provider;
using Microsoft.Maui.ApplicationModel;

namespace CardexMobile.Services;

// Extrait de CsvExportService (2026-12-26) pour être réutilisé par toute fonctionnalité qui doit
// écrire un fichier dans Downloads/ (CSV, backup JSON...). MediaStore.Downloads (collection dédiée)
// existe depuis l'API 29 — en dessous, scoped storage n'existe pas encore et on peut écrire
// directement dans le dossier public Downloads, à condition d'avoir WRITE_EXTERNAL_STORAGE
// (déclarée avec maxSdkVersion=28 dans le manifest, puisqu'elle ne sert qu'à ce repli et serait
// sinon inutilement signalée par le Play Store).
public static class DownloadsFileWriter
{
    public static async Task WriteAsync(string fileName, string mimeType, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var context = Android.App.Application.Context;

        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
        {
            var values = new ContentValues();
            values.Put(MediaStore.MediaColumns.DisplayName, fileName);
            values.Put(MediaStore.MediaColumns.MimeType, mimeType);
            values.Put(MediaStore.MediaColumns.RelativePath, Android.OS.Environment.DirectoryDownloads);

            var resolver = context.ContentResolver!;
            var uri = resolver.Insert(MediaStore.Downloads.ExternalContentUri!, values)
                ?? throw new IOException("Could not create file in Downloads");
            using var stream = resolver.OpenOutputStream(uri)
                ?? throw new IOException("Could not open output stream for Downloads file");
            stream.Write(bytes, 0, bytes.Length);
        }
        else
        {
            var status = await Permissions.RequestAsync<Permissions.StorageWrite>();
            if (status != PermissionStatus.Granted)
                throw new UnauthorizedAccessException("Storage permission denied");

            var dir = Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDownloads)!;
            Directory.CreateDirectory(dir.AbsolutePath);
            File.WriteAllBytes(Path.Combine(dir.AbsolutePath, fileName), bytes);
        }
    }
}
