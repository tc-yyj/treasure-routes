using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static TreasureRoutes.NavalArt;

namespace TreasureRoutes
{
    [Serializable]
    public sealed class NavalSoundSettings
    {
        public float music=.45f, effects=1f;
        public bool musicMuted, effectsMuted;
        public void Validate()
        {
            music=float.IsNaN(music)||float.IsInfinity(music) ? .45f : Mathf.Clamp01(music);
            effects=float.IsNaN(effects)||float.IsInfinity(effects)?1f:Mathf.Clamp01(effects);
        }
    }

    public partial class TreasureGame
    {
        NavalMusicPlayer musicPlayer;
        NavalSoundSettings soundSettings=new NavalSoundSettings();
        bool soundSettingsDirty, outcomePlayed, completedMusicShown, musicSmoke;
        string soundSettingsFile, soundSettingsError="";
        Battle musicBattle;

        void InitMusic()
        {
            soundSettingsFile=Path.Combine(Application.persistentDataPath,"audio-settings-v1.json");
            if(!smoke)ReadSoundSettings();
            soundSettings.Validate();
            musicPlayer=gameObject.AddComponent<NavalMusicPlayer>();
            ApplySoundSettings();UpdateMusicContext();
        }
        void ReadSoundSettings()
        {
            if(File.Exists(soundSettingsFile))
            {
                try { soundSettings=JsonUtility.FromJson<NavalSoundSettings>(File.ReadAllText(soundSettingsFile))??new NavalSoundSettings(); }
                catch(Exception error) { Debug.LogWarning("Audio preferences reset to defaults: "+error.Message); }
            }
            soundSettings.Validate();
        }
        void ApplySoundSettings()
        {
            soundSettings.Validate();
            if(musicPlayer!=null){musicPlayer.Level=soundSettings.music;musicPlayer.Muted=soundSettings.musicMuted;}
            muted=soundSettings.effectsMuted;
            if(audioSource!=null){audioSource.volume=.22f*soundSettings.effects;audioSource.mute=muted;}
        }
        void SaveSoundSettings()
        {
            if(!soundSettingsDirty||(smoke&&!musicSmoke))return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(soundSettingsFile));
                File.WriteAllText(soundSettingsFile,JsonUtility.ToJson(soundSettings,true));
                soundSettingsDirty=false;soundSettingsError="";
            }
            catch(Exception error){soundSettingsError="声音设置未能保存，下次启动将使用原设置。";Debug.LogWarning(error.Message);}
        }
        void OnApplicationQuit() { SaveSoundSettings(); }
        void OpenSoundSettings() { if(overlay==""){overlay="audioSettings";ordering=dragging=panning=false;} }
        void CloseSoundSettings() { SaveSoundSettings();overlay=""; }
        NavalMusicMood DesiredMusicMood()
        {
            if(showTitleScreen||mode!="battle"||battle==null||battle.Settled)return NavalMusicMood.Voyage;
            if(battle.Defeated)return NavalMusicMood.Silent;
            if(battle.Clear)return NavalMusicMood.Voyage;
            return battle.boss?NavalMusicMood.Royal:NavalMusicMood.Battle;
        }
        void UpdateMusicContext()
        {
            if(musicPlayer==null)return;
            musicPlayer.SetMood(DesiredMusicMood());
            if(musicBattle!=battle)
            {musicBattle=battle;outcomePlayed=false;musicPlayer.StopOutcome();}
            if(!showTitleScreen&&mode=="battle"&&battle!=null&&!outcomePlayed&&(battle.Defeated||battle.Clear))
            {
                outcomePlayed=true;
                bool won=!battle.Defeated&&(battle.sunkEnemies>0||battle.ships.Any(ship=>ship.enemy&&ship.surrendered));
                if(battle.Defeated||won)musicPlayer.PlayOutcome(won);
            }
            if(overlay=="royalVoyageComplete"&&!completedMusicShown)
            {completedMusicShown=true;musicPlayer.PlayOutcome(true);}
            else if(overlay!="royalVoyageComplete")completedMusicShown=false;
        }

        float SoundSlider(Rect r,float value)
        {
            Box(new Rect(r.x,r.y+12,r.width,5),Hex("294249"));
            Box(new Rect(r.x,r.y+12,r.width*value,5),Gold);
            var slider=new GUIStyle(GUI.skin.horizontalSlider);slider.normal.background=null;slider.fixedHeight=28;
            var thumb=new GUIStyle(GUI.skin.horizontalSliderThumb);thumb.fixedWidth=16;thumb.fixedHeight=28;
            return GUI.HorizontalSlider(r,value,0,1,slider,thumb);
        }
        bool DrawSoundSettings()
        {
            if(overlay!="audioSettings")return false;
            Box(new Rect(0,0,1600,1000),new Color(0,0,0,.8f));
            NauticalPanel(new Rect(310,145,980,720));
            Text(new Rect(354,181,810,47),"声 音 设 置",32,Paper);
            Text(new Rect(355,240,870,29),"音乐独立播放 · 战斗倍速不会改变音乐速度",18,Muted);
            bool changed=false;
            Text(new Rect(355,294,220,34),"背景音乐",23,Paper);
            Text(new Rect(1030,294,65,30),Mathf.RoundToInt(soundSettings.music*100)+"%",21,Gold);
            float next=SoundSlider(new Rect(565,294,440,30),soundSettings.music);
            if(!Mathf.Approximately(next,soundSettings.music)){soundSettings.music=next;changed=true;}
            if(Button(new Rect(1120,285,125,46),soundSettings.musicMuted?"音乐 关":"音乐 开"))
            {soundSettings.musicMuted=!soundSettings.musicMuted;changed=true;}
            Text(new Rect(355,369,220,34),"战斗音效",23,Paper);
            Text(new Rect(1030,369,65,30),Mathf.RoundToInt(soundSettings.effects*100)+"%",21,Gold);
            next=SoundSlider(new Rect(565,369,440,30),soundSettings.effects);
            if(!Mathf.Approximately(next,soundSettings.effects)){soundSettings.effects=next;changed=true;}
            if(Button(new Rect(1120,360,125,46),soundSettings.effectsMuted?"音效 关":"音效 开"))
            {soundSettings.effectsMuted=!soundSettings.effectsMuted;changed=true;}
            if(changed){soundSettingsDirty=true;ApplySoundSettings();}
            Text(new Rect(355,426,870,26),"当前乐曲："+musicPlayer.TrackTitle,18,Muted);
            StoryRule(357,474,882,LineColor);
            Text(new Rect(355,494,890,28),"音乐鸣谢",22,Gold);
            Text(new Rect(355,532,890,83),"The Medieval Banquet · The Buccaneer's Haul · The Kraken's Pursuit\nMusic by Shane Ivers — https://www.silvermansound.com\nCC BY 4.0 · 播放时调整音量、循环与渐变过渡",17,Paper);
            Text(new Rect(355,624,890,48),"胜利 / 失败短乐：Kenney · Music Jingles · CC0\n完整曲目来源与授权说明随游戏附带。",17,Muted);
            if(QuietButton(new Rect(355,696,192,38),"作曲者与曲库"))Application.OpenURL("https://www.silvermansound.com");
            if(QuietButton(new Rect(568,696,192,38),"音乐授权说明"))Application.OpenURL("https://creativecommons.org/licenses/by/4.0/");
            Text(new Rect(355,746,570,28),soundSettingsError,16,Gold);
            if(Button(new Rect(990,773,255,50),"完成 · 返回",true,true))CloseSoundSettings();
            return true;
        }
    }
}
