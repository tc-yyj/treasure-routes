using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        string musicReport;
        int musicChecks;
        void MusicCheck(bool condition,string message)
        {
            File.AppendAllText(musicReport,(condition?"PASS: ":"FAIL: ")+message+"\n");
            if(!condition)throw new Exception("MUSIC SMOKE: "+message);
            musicChecks++;
        }
        IEnumerator MusicPicture(string folder,string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,name));
            yield return null;
        }
        IEnumerator MusicSmoke(string folder)
        {
            folder=Path.GetFullPath(folder);Directory.CreateDirectory(folder);
            musicReport=Path.Combine(folder,"music-smoke.txt");File.WriteAllText(musicReport,"Isolated audio integration checks; no user campaign/settings are read or written.\n");
            soundSettingsFile=Path.Combine(folder,"isolated-audio-settings.json");
            saveFile=Path.Combine(folder,"isolated-campaign.json");
            musicSmoke=true;showTitleScreen=true;mode="map";overlay="";battle=null;
            MusicCheck(smoke,"test recognized before any user save/preferences load");
            foreach(var clip in musicPlayer.tracks)
                MusicCheck(clip!=null&&clip.loadState==AudioDataLoadState.Loaded&&clip.length>60,"full-length music decoded: "+(clip==null?"missing":clip.name+" / "+clip.length.ToString("F1")+" seconds"));
            MusicCheck(musicPlayer.victory!=null&&musicPlayer.defeat!=null,"both result jingles imported");
            yield return new WaitForSecondsRealtime(3);
            MusicCheck(musicPlayer.Mood==NavalMusicMood.Voyage&&musicPlayer.Current.isPlaying&&musicPlayer.Current.time>1,"title starts voyage music");
            float[] signal=new float[2048];bool audible=false;
            // Warm the output-analysis buffer before inspecting it: its first
            // request can precede the mixer filling the newly allocated buffer.
            for(int sample=0;sample<12&&!audible;sample++)
            {
                musicPlayer.Current.GetOutputData(signal,0);
                audible=signal.Any(value=>Mathf.Abs(value)>.00001f);
                if(!audible)yield return new WaitForSecondsRealtime(.1f);
            }
            File.AppendAllText(musicReport,"Audio diagnostics: volume="+musicPlayer.Current.volume+" time="+musicPlayer.Current.time+" virtual="+musicPlayer.Current.isVirtual+" listener="+AudioListener.volume+" channels="+musicPlayer.Current.clip.channels+"\n");
            MusicCheck(audible,"music voice produces non-zero decoded audio samples");
            yield return MusicPicture(folder,"01-title-music.png");
            float head=musicPlayer.Current.time;int transitions=musicPlayer.Transitions;
            OpenSoundSettings();yield return new WaitForSecondsRealtime(.3f);
            MusicCheck(overlay=="audioSettings"&&musicPlayer.Transitions==transitions&&musicPlayer.Current.time>head,"opening settings preserves track position");
            yield return MusicPicture(folder,"02-sound-settings.png");
            soundSettings.music=.31f;soundSettings.effects=.62f;soundSettings.musicMuted=true;soundSettings.effectsMuted=false;
            soundSettingsDirty=true;ApplySoundSettings();yield return null;
            MusicCheck(musicPlayer.voices.All(voice=>voice.volume==0)&&!audioSource.mute,"music mute leaves effects enabled");
            CloseSoundSettings();
            MusicCheck(File.Exists(soundSettingsFile)&&!soundSettingsDirty,"closing settings persists audio preferences to isolated file");
            soundSettings=new NavalSoundSettings();ReadSoundSettings();ApplySoundSettings();
            MusicCheck(Mathf.Abs(soundSettings.music-.31f)<.001f&&Mathf.Abs(soundSettings.effects-.62f)<.001f&&soundSettings.musicMuted,"preferences reload volume and mute independently");
            soundSettings.musicMuted=false;soundSettings.effectsMuted=true;ApplySoundSettings();yield return null;
            MusicCheck(musicPlayer.Current.volume>0&&audioSource.mute,"effects mute leaves music enabled");
            soundSettings=new NavalSoundSettings();ApplySoundSettings();
            head=musicPlayer.Current.time;transitions=musicPlayer.Transitions;
            showTitleScreen=false;mode="map";yield return new WaitForSecondsRealtime(.3f);
            MusicCheck(musicPlayer.Transitions==transitions&&musicPlayer.Current.time>head,"title to map keeps the same performance playing");
            StartNavalLab(1);yield return new WaitForSecondsRealtime(.35f);
            MusicCheck(musicPlayer.Mood==NavalMusicMood.Battle&&musicPlayer.voices.Count(voice=>voice.isPlaying&&voice.volume>0)==2,"entering battle overlaps voices for crossfade");
            yield return new WaitForSecondsRealtime(2.1f);
            MusicCheck(musicPlayer.voices.Count(voice=>voice.isPlaying)==1,"outgoing track stops after crossfade");
            foreach(int speed in new[]{1,2,3})
            {
                battleSpeed=speed;float clock=Time.realtimeSinceStartup;head=musicPlayer.Current.time;
                yield return new WaitForSecondsRealtime(.8f);
                float elapsed=Time.realtimeSinceStartup-clock,played=musicPlayer.Current.time-head;
                MusicCheck(musicPlayer.Current.pitch==1&&Mathf.Abs(played-elapsed)<.25f,"music advances in real seconds at battle speed "+speed+"x while tactical pause is active");
            }
            battle.boss=true;yield return new WaitForSecondsRealtime(2.4f);
            MusicCheck(musicPlayer.Mood==NavalMusicMood.Royal&&musicPlayer.Current.clip==musicPlayer.tracks[2],"royal battle selects its dedicated score");
            musicPlayer.Current.time=musicPlayer.Current.clip.length-1.7f;transitions=musicPlayer.Transitions;
            yield return new WaitForSecondsRealtime(.3f);
            MusicCheck(musicPlayer.Transitions==transitions+1&&musicPlayer.Current.time<2&&musicPlayer.voices.All(voice=>voice.isPlaying),"end of track crossfades into the next loop");
            yield return new WaitForSecondsRealtime(2.2f);
            foreach(var enemy in battle.ships.Where(ship=>ship.enemy).ToArray())battle.Sink(enemy);
            yield return new WaitForSecondsRealtime(.2f);
            MusicCheck(musicPlayer.Mood==NavalMusicMood.Voyage&&musicPlayer.cueVoice.clip==musicPlayer.victory&&musicPlayer.cueVoice.isPlaying,"cleared battle plays victory cue and calms the music");
            head=musicPlayer.cueVoice.time;yield return new WaitForSecondsRealtime(.15f);
            MusicCheck(musicPlayer.cueVoice.time>head,"victory cue does not restart every frame");
            StartNavalLab(1);yield return new WaitForSecondsRealtime(2.3f);
            battle.Sink(battle.ships.First(ship=>!ship.enemy));yield return new WaitForSecondsRealtime(.2f);
            MusicCheck(musicPlayer.Mood==NavalMusicMood.Silent&&musicPlayer.cueVoice.clip==musicPlayer.defeat&&musicPlayer.cueVoice.isPlaying,"defeat plays its own cue and fades battle music out");
            yield return new WaitForSecondsRealtime(2.1f);
            MusicCheck(musicPlayer.voices.All(voice=>!voice.isPlaying),"defeat does not keep looping combat music");
            LeaveNavalLab();showTitleScreen=true;overlay="";yield return new WaitForSecondsRealtime(2.3f);
            MusicCheck(musicPlayer.Mood==NavalMusicMood.Voyage&&musicPlayer.Current.isPlaying,"return to title restores voyage music");
            OpenSoundSettings();yield return MusicPicture(folder,"03-settings-after-battle.png");CloseSoundSettings();
            var credits=Resources.Load<TextAsset>("MusicCredits");
            MusicCheck(credits!=null&&credits.text.Contains("Shane Ivers")&&credits.text.Contains("CC BY 4.0")&&credits.text.Contains("Kenney"),"distribution includes author and license credits");
            File.AppendAllText(musicReport,"TOTAL: "+musicChecks+" PASSED\n");
            Debug.Log("MUSIC RUNTIME SMOKE PASSED: "+musicChecks+" checks");
            musicSmoke=false;Application.Quit();
        }
    }
}
