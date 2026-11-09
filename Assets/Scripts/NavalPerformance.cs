using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace TreasureRoutes
{
    public partial class TreasureGame
    {
        [Serializable] class MatchPerformance
        {
            public string scenario, outcome;
            public bool completed;
            public float battleSeconds, wallSeconds;
            public int frames, shots, hits, sunk, playerSurvivors, enemySurvivors;
            public int peakProjectiles, peakEffects, slowFramesOver33ms, slowFramesOver50ms, gcCollections;
            public double averageFps, frameP95Ms, frameP99Ms, worstFrameMs;
            public double tickAverageMs, tickP95Ms, tickP99Ms, worstTickMs;
            public double peakUnityMemoryMB, peakManagedMemoryMB;
            public int styleCacheStart, styleCacheEnd;
        }
        [Serializable] class PerformanceReport
        {
            public string version="P"+Application.version, resolution, cpu, gpu, operatingSystem, method;
            public int frameLimit, vSync, systemMemoryMB;
            public bool passed;
            public List<MatchPerformance> matches=new List<MatchPerformance>();
        }
        readonly List<double> measuredFrames=new List<double>(30000);
        readonly List<double> measuredTicks=new List<double>(30000);
        MatchPerformance recordingMatch;
        int recordingGc;
        long performanceLastFrameStamp;

        void TickBattle(float dt)
        {
            if(recordingMatch==null){battle.AdvanceRealtime(dt,battleSpeed);return;}
            long start=Stopwatch.GetTimestamp();
            battle.AdvanceRealtime(dt,battleSpeed);
            measuredTicks.Add((Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency);
        }
        void LateUpdate()
        {
            if(recordingMatch==null)return;
            long now=Stopwatch.GetTimestamp();
            if(performanceLastFrameStamp!=0)
                measuredFrames.Add((now-performanceLastFrameStamp)*1000.0/Stopwatch.Frequency);
            performanceLastFrameStamp=now;
            recordingMatch.peakProjectiles=Math.Max(recordingMatch.peakProjectiles,battle.shots.Count);
            recordingMatch.peakEffects=Math.Max(recordingMatch.peakEffects,battle.effects.Count);
            if(measuredFrames.Count%30==0)
            {
                recordingMatch.peakUnityMemoryMB=Math.Max(recordingMatch.peakUnityMemoryMB,Profiler.GetTotalAllocatedMemoryLong()/1048576.0);
                recordingMatch.peakManagedMemoryMB=Math.Max(recordingMatch.peakManagedMemoryMB,GC.GetTotalMemory(false)/1048576.0);
            }
        }
        static double Percentile(List<double> sorted,double p)
        {return sorted.Count==0?0:sorted[Math.Min(sorted.Count-1,(int)Math.Ceiling(sorted.Count*p)-1)];}

        IEnumerator NavalPerformance(string folder)
        {
            Directory.CreateDirectory(folder);
            var report=new PerformanceReport{
                resolution=Screen.width+" x "+Screen.height,cpu=SystemInfo.processorType,gpu=SystemInfo.graphicsDeviceName,
                operatingSystem=SystemInfo.operatingSystem,systemMemoryMB=SystemInfo.systemMemorySize,
                frameLimit=Application.targetFrameRate,vSync=QualitySettings.vSyncCount,
                method="Windows实机、正常1倍速、音效与射界开启；整场至胜负后沉船动画结束。帧间隔由Stopwatch单调时钟在相邻LateUpdate间测量，包含等待与桌面调度，不等同GPU耗时；Tick耗时仅为战斗模拟CPU时间。截图与开场预热不计入采样。"};
            bool fiveOnly=Environment.GetCommandLineArgs().Contains("-performance-five-only");
            bool doubleSpeed=Environment.GetCommandLineArgs().Contains("-performance-double-speed");
            bool tripleSpeed=Environment.GetCommandLineArgs().Contains("-performance-triple-speed");
            int measuredSpeed=tripleSpeed?3:doubleSpeed?2:1;
            if(measuredSpeed>1)report.method=report.method.Replace("正常1倍速",measuredSpeed+"倍速");
            int[] sizes=fiveOnly?new[]{5}:new[]{1,3,5};
            for(int run=0;run<sizes.Length;run++)
            {
                StartNavalLab(sizes[run]);
                battleSpeed=measuredSpeed;
                string label=sizes[run]+"v"+sizes[run]+(sizes[run]==5?"-cross-encounter":"-encounter");
                yield return new WaitForSecondsRealtime(1);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,label+"-start.png"));
                yield return new WaitForEndOfFrame();yield return null;
                measuredFrames.Clear();measuredTicks.Clear();recordingGc=GC.CollectionCount(0);performanceLastFrameStamp=0;
                var match=new MatchPerformance{scenario=label,styleCacheStart=styles.Count};
                float start=Time.realtimeSinceStartup,decidedAt=-1;
                recordingMatch=match;paused=false;
                while(Time.realtimeSinceStartup-start<360)
                {
                    yield return null;
                    if(battle.Clear||battle.Defeated)
                    {
                        if(decidedAt<0){decidedAt=Time.realtimeSinceStartup;match.battleSeconds=battle.time;}
                        if(Time.realtimeSinceStartup-decidedAt>=3.6f)break;
                    }
                }
                recordingMatch=null;paused=true;
                match.completed=battle.Clear||battle.Defeated;
                match.outcome=battle.Clear&&battle.Defeated?"双方沉没":battle.Clear?"己方胜利":battle.Defeated?"敌方胜利":"超时未结束";
                if(!match.completed)match.battleSeconds=battle.time;
                match.wallSeconds=Time.realtimeSinceStartup-start;
                match.frames=measuredFrames.Count;match.shots=battle.shotEvents;match.hits=battle.hitEvents;match.sunk=battle.sinkEvents;
                match.playerSurvivors=battle.ships.Count(s=>!s.enemy&&s.Fighting);match.enemySurvivors=battle.ships.Count(s=>s.enemy&&s.Fighting);
                match.slowFramesOver33ms=measuredFrames.Count(x=>x>1000.0/30);match.slowFramesOver50ms=measuredFrames.Count(x=>x>50);
                match.gcCollections=GC.CollectionCount(0)-recordingGc;match.styleCacheEnd=styles.Count;
                match.averageFps=measuredFrames.Count==0?0:1000.0/measuredFrames.Average();
                measuredFrames.Sort();measuredTicks.Sort();
                match.frameP95Ms=Percentile(measuredFrames,.95);match.frameP99Ms=Percentile(measuredFrames,.99);match.worstFrameMs=Percentile(measuredFrames,1);
                match.tickAverageMs=measuredTicks.Count==0?0:measuredTicks.Average();match.tickP95Ms=Percentile(measuredTicks,.95);match.tickP99Ms=Percentile(measuredTicks,.99);match.worstTickMs=Percentile(measuredTicks,1);
                report.matches.Add(match);
                File.WriteAllText(Path.Combine(folder,"performance.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(folder,"progress.txt"),label+": "+match.outcome+", simulation="+match.battleSeconds.ToString("F1")+"s, fps="+match.averageFps.ToString("F1"));
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,label+"-end.png"));yield return new WaitForEndOfFrame();
            }
            report.passed=report.matches.All(m=>m.completed&&m.shots>0&&m.hits>0);
            File.WriteAllText(Path.Combine(folder,"performance.json"),JsonUtility.ToJson(report,true));
            var summary=new StringBuilder("珍宝航线 P"+Application.version+" · 完整海战性能实测\n\n");
            summary.AppendLine(report.resolution+" / "+report.cpu+" / "+report.gpu);
            summary.AppendLine(report.method+"\n");
            foreach(var m in report.matches)
            {
                summary.AppendLine(m.scenario+"："+m.outcome+"；战斗 "+m.battleSeconds.ToString("F1")+" 秒；发射 "+m.shots+"，命中 "+m.hits+"，沉没 "+m.sunk+"。");
                summary.AppendLine("平均 "+m.averageFps.ToString("F1")+" FPS；帧耗时 P95 / P99 / 最大 = "+m.frameP95Ms.ToString("F2")+" / "+m.frameP99Ms.ToString("F2")+" / "+m.worstFrameMs.ToString("F2")+" ms。");
                summary.AppendLine("模拟CPU平均 / P99 / 最大 = "+m.tickAverageMs.ToString("F3")+" / "+m.tickP99Ms.ToString("F3")+" / "+m.worstTickMs.ToString("F3")+" ms；大于50ms帧 "+m.slowFramesOver50ms+" / "+m.frames+"。");
                summary.AppendLine("Unity已分配内存峰值 "+m.peakUnityMemoryMB.ToString("F1")+" MB；托管内存峰值 "+m.peakManagedMemoryMB.ToString("F1")+" MB；运行时GC计数增量 "+m.gcCollections+"（此计数依Unity回收实现，不能直接视为完整停顿次数）。\n");
            }
            summary.AppendLine(report.passed?"PASS：所有完整交战均分出胜负。":"FAIL：存在未完成的交战，请查看详细数据。");
            File.WriteAllText(Path.Combine(folder,"完整海战性能.txt"),summary.ToString());
            yield return new WaitForSecondsRealtime(.5f);Application.Quit(report.passed?0:1);
        }
    }
}

