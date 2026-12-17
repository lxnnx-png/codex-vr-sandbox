using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Process = System.Diagnostics.Process;
using StartInfo = System.Diagnostics.ProcessStartInfo;

public partial class SpatialClient
{
    AudioClip voice;
    string microphone;
    float voiceStart;
    bool recording, transcribing;

    void BeginVoice()
    {
        if (recording || transcribing) return;
        if (!menu || page!=Page.Codex) SetMenu(true);
        var devices=Microphone.devices;
        if (devices.Length==0) { status="Kein Mikrofon. Prüfe den Windows-Mikrofonzugriff."; return; }
        microphone=vr ? Array.Find(devices,d=>d.IndexOf("Oculus",StringComparison.OrdinalIgnoreCase)>=0 ||
            d.IndexOf("Quest",StringComparison.OrdinalIgnoreCase)>=0) : null;
        try {
            voice=Microphone.Start(microphone,false,26,16000);
            if(!voice) throw new Exception("Mikrofon konnte nicht gestartet werden.");
            voiceStart=Time.realtimeSinceStartup;
            recording=true;
            status="Sprich jetzt · "+(microphone ?? "Windows-Standardmikrofon");
        } catch(Exception e) { status=e.Message; }
    }

    void StopRecording()
    {
        if (recording) Microphone.End(microphone);
        recording=false;
        if (voice) Destroy(voice);
        voice=null;
    }

    async void EndVoice()
    {
        if (!recording) return;
        try {
            int length=Microphone.GetPosition(microphone);
            if (length<3200) throw new Exception("Aufnahme zu kurz. X halten und A zum Sprechen drücken.");
            var samples=new float[length*voice.channels];
            if (!voice.GetData(samples,0)) throw new Exception("Aufnahme fehlgeschlagen.");
            int channels=voice.channels, frequency=voice.frequency;
            StopRecording();
            transcribing=true;
            status="Sprache wird lokal erkannt …";
            var exe=Path.Combine(Application.dataPath,"..","SpatialSpeech.exe");
            if(Application.isEditor) exe=Path.Combine(Application.dataPath,"..","..","WindowsLive","SpatialSpeech.exe");
            var phrase=await Task.Run(()=>Recognize(exe,samples,channels,frequency));
            if(!this) return;
            if(phrase.Length==0) {status="Keine Sprache erkannt. Bitte erneut versuchen."; return;}
            input=(input+" "+phrase).Trim();
            if(input.Length>6000) input=input.Substring(0,6000);
            status="Diktat prüfen und mit Codex senden.";
        } catch(Exception e) {status=e.Message;}
        finally { StopRecording(); transcribing=false; }
    }

    static string Recognize(string exe,float[] samples,int channels,int frequency)
    {
        using var process=Process.Start(new StartInfo {
            FileName=exe, UseShellExecute=false, CreateNoWindow=true,
            RedirectStandardInput=true, RedirectStandardOutput=true, StandardOutputEncoding=Encoding.UTF8
        });
        var result=process.StandardOutput.ReadToEndAsync();
        using (var stream=new BinaryWriter(process.StandardInput.BaseStream)) {
            int count=(int)((long)samples.Length/channels*16000/frequency);
            for(int i=0;i<count;i++) {
                int frame=(int)((long)i*frequency/16000)*channels;
                float sample=Math.Max(-1,Math.Min(1,samples[frame]));
                stream.Write((short)(sample*32767));
            }
        }
        if(!process.WaitForExit(30000)) {
            process.Kill();
            throw new Exception("Zeitüberschreitung bei der Spracherkennung.");
        }
        string output=result.GetAwaiter().GetResult().Trim().Replace(Environment.NewLine," ");
        if(process.ExitCode!=0) throw new Exception(output);
        return output;
    }
}
