using System;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Text;
using System.Threading;

// .NET Framework's local desktop recognizer reads a single 16 kHz mono utterance.
static class SpatialSpeech
{
    static int Main()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try {
            var german = SpeechRecognitionEngine.InstalledRecognizers()
                .FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == "de");
            if (german == null) throw new Exception("Deutsche Windows-Spracherkennung fehlt.");
            using (var engine = new SpeechRecognitionEngine(german))
            using (var audio = new MemoryStream())
            using (var finished = new ManualResetEvent(false)) {
                Console.OpenStandardInput().CopyTo(audio);
                audio.Position = 0;
                engine.LoadGrammar(new DictationGrammar());
                var create = new GrammarBuilder { Culture = german.Culture };
                create.Append(new Choices("erstelle", "baue", "erzeuge", "platziere", "entferne", "lösche"));
                create.Append(new Choices("einen", "eine", "ein", "den", "die", "das"));
                create.Append(new Choices("roten", "grünen", "blauen", "gelben", "weißen", "schwarzen",
                    "rote", "grüne", "blaue", "gelbe", "weiße", "schwarze", "großen", "kleinen"), 0, 1);
                create.Append(new Choices("Würfel", "Kugel", "Ball", "Box", "Ampel", "Tisch", "Fernseher",
                    "Bildschirm", "Lampe", "Stuhl", "Wand", "Tür", "Raum", "Schalter"));
                engine.LoadGrammar(new Grammar(create));
                engine.SetInputToAudioStream(audio, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                Exception error = null;
                engine.SpeechRecognized += (sender, e) => Console.WriteLine(e.Result.Text);
                engine.RecognizeCompleted += (sender, e) => { error = e.Error; finished.Set(); };
                engine.RecognizeAsync(RecognizeMode.Multiple);
                if (!finished.WaitOne(25000)) throw new TimeoutException("Spracherkennung dauert zu lange.");
                if (error != null) throw error;
            }
            return 0;
        } catch (Exception e) {
            Console.WriteLine(e.Message);
            return 1;
        }
    }
}
