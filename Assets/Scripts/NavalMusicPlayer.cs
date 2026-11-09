using UnityEngine;

namespace TreasureRoutes
{
    public enum NavalMusicMood { Voyage, Battle, Royal, Silent }

    // Two music voices crossfade in real time, independently of the battle clock.
    public sealed class NavalMusicPlayer : MonoBehaviour
    {
        public readonly AudioClip[] tracks = new AudioClip[3];
        public readonly AudioSource[] voices = new AudioSource[2];
        public AudioSource cueVoice;
        public AudioClip victory, defeat;
        public NavalMusicMood Mood { get; private set; }
        public int ActiveVoice { get; private set; }
        public int Transitions { get; private set; }
        public float Level = .45f;
        public bool Muted;
        readonly float[] gains = new float[2];
        float duck = 1;
        bool initialized;
        const float FadeSeconds = 2f;
        public AudioSource Current { get { return voices[ActiveVoice]; } }
        public string TrackTitle { get { return Mood==NavalMusicMood.Voyage?"The Medieval Banquet":Mood==NavalMusicMood.Battle?"The Buccaneer's Haul":Mood==NavalMusicMood.Royal?"The Kraken's Pursuit":"战斗结束"; } }

        void Awake()
        {
            tracks[0]=Resources.Load<AudioClip>("NavalMusic/the-medieval-banquet");
            tracks[1]=Resources.Load<AudioClip>("NavalMusic/the-buccaneers-haul");
            tracks[2]=Resources.Load<AudioClip>("NavalMusic/the-krakens-pursuit");
            victory=Resources.Load<AudioClip>("NavalMusic/victory");
            defeat=Resources.Load<AudioClip>("NavalMusic/defeat");
            for(int i=0;i<2;i++)voices[i]=NewVoice();
            cueVoice=NewVoice();
        }
        AudioSource NewVoice()
        {
            var voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.loop=false;voice.spatialBlend=0;
            voice.pitch=1;voice.volume=0;voice.ignoreListenerPause=true;voice.priority=160;
            return voice;
        }
        public void SetMood(NavalMusicMood mood)
        {
            if(initialized&&Mood==mood)return;
            initialized=true;Mood=mood;
            if(mood==NavalMusicMood.Silent)return;
            BeginTrack(tracks[(int)mood]);
        }
        void BeginTrack(AudioClip clip)
        {
            if(clip==null){Debug.LogWarning("Missing naval music clip for "+Mood);return;}
            // Retain the louder voice on a rapid scene change to avoid a pop.
            int next=gains[0]<=gains[1]?0:1;
            voices[next].Stop();voices[next].clip=clip;voices[next].volume=0;
            gains[next]=0;voices[next].time=0;voices[next].Play();
            ActiveVoice=next;Transitions++;
        }
        public void PlayOutcome(bool won)
        {
            cueVoice.Stop();cueVoice.clip=won?victory:defeat;
            if(cueVoice.clip!=null){cueVoice.volume=Muted?0:Level*.35f;cueVoice.Play();}
        }
        public void StopOutcome() { cueVoice.Stop(); }
        void Update()
        {
            if(!initialized)return;
            float dt=Time.unscaledDeltaTime;
            if(Mood!=NavalMusicMood.Silent&&Current.clip!=null
                &&(Current.time>=Current.clip.length-FadeSeconds||!Current.isPlaying))
                BeginTrack(tracks[(int)Mood]);
            duck=Mathf.MoveTowards(duck,cueVoice.isPlaying ? .2f : 1,dt*2.5f);
            for(int i=0;i<2;i++)
            {
                float target=Mood!=NavalMusicMood.Silent&&i==ActiveVoice?1:0;
                gains[i]=Mathf.MoveTowards(gains[i],target,dt/FadeSeconds);
                voices[i].pitch=1;
                voices[i].volume=Muted?0:gains[i]*Mathf.Clamp01(Level)*.28f*duck;
                if(target==0&&gains[i]==0&&voices[i].isPlaying)voices[i].Stop();
            }
            cueVoice.pitch=1;cueVoice.volume=Muted?0:Mathf.Clamp01(Level)*.35f;
        }
    }
}
