using Android.Gms.Extensions;
using Android.Graphics;
using Xamarin.Google.MLKit.Vision.Common;
using Xamarin.Google.MLKit.Vision.Text;
using Xamarin.Google.MLKit.Vision.Text.Japanese;

namespace CardexMobile.Services;

// Reconnaisseur ML Kit japonais (voir project_ocr_scan + étude 2026-12-13) — n'a RIEN à voir avec
// Plugin.Maui.OCR (reconnaisseur latin uniquement) : appel direct au reconnaisseur ML Kit japonais,
// livré via Google Play Services en module dynamique (pas embarqué dans l'APK comme le latin), ce
// qui nécessite un compte Google connecté sur l'appareil pour le tout premier téléchargement du
// modèle (confirmé en test réel — échoue avec "Waiting for the text optional module to be
// downloaded" tant qu'aucun compte n'est connecté). Utilisé par CardScanService.ScanAsync quand
// AppSettings.JapaneseCatalog est actif, et par le bouton de debug "Test Japanese OCR" (ScanTestPage)
// qui a servi à valider la précision brute avant d'investir dans le matching catalogue JP.
public class JapaneseOcrService
{
    public async Task<string> RecognizeAsync(byte[] photoBytes)
    {
        using var bitmap = BitmapFactory.DecodeByteArray(photoBytes, 0, photoBytes.Length)
            ?? throw new InvalidOperationException("Could not decode image.");

        var image = InputImage.FromBitmap(bitmap, 0);
        var options = new JapaneseTextRecognizerOptions.Builder().Build();
        using var recognizer = TextRecognition.GetClient(options);

        var result = await recognizer.Process(image).AsAsync<Text>();
        return result?.GetText() ?? "";
    }
}
