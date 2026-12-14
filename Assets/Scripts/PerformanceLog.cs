using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;

namespace MintUnityFull {
 public sealed class PerformanceLog:MonoBehaviour {
  public string Folder {get;private set;}
  public float Fps {get;private set;}
  public double CpuPercent {get;private set;}
  public double WorkingMB {get;private set;}
  public double P95Ms {get;private set;}
  public string Status {get;private set;}="Warming up";
  StreamWriter csv;
  Process process;
  Stopwatch clock;
  double lastWall,lastCpu;
  int frames;
  readonly List<float> frameIntervals=new List<float>(120);
  FullPet controller;
  ProfilerRecorder presentWait,targetWait;
  readonly Dictionary<string,ProfilerRecorder> frameProbes=new Dictionary<string,ProfilerRecorder>();bool frameProbeSaved;
  [StructLayout(LayoutKind.Sequential)] struct MemoryCounters {
   public uint cb,pageFaultCount;
   public UIntPtr peakWorkingSet,workingSet,quotaPeakPagedPool,quotaPagedPool,quotaPeakNonPagedPool,quotaNonPagedPool,pagefile,peakPagefile,privateUsage;
  }
  [DllImport("psapi.dll",SetLastError=true)] static extern bool GetProcessMemoryInfo(IntPtr handle,out MemoryCounters counters,uint size);
  void ReadMemory(out double working,out double privateMB){
   #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
   if(GetProcessMemoryInfo(new IntPtr(-1),out var counters,(uint)Marshal.SizeOf<MemoryCounters>())) {
    working=counters.workingSet.ToUInt64()/1048576.0;privateMB=counters.privateUsage.ToUInt64()/1048576.0;return;
   }
   working=privateMB=double.NaN;
   #else
   working=process.WorkingSet64/1048576.0;privateMB=process.PrivateMemorySize64/1048576.0;
   #endif
  }
  [Serializable] class Machine {public string unity,cpu,gpu,graphicsApi,os; public int logicalCores,systemMemoryMB,gpuMemoryMB;public double refreshHz;public string note;}
  void Start() {
   controller=GetComponent<FullPet>();
   bool production=Array.IndexOf(Environment.GetCommandLineArgs(),"--measure-production")>=0;
   if(!controller.TestMode&&!production){enabled=false;return;}
   if(!production){presentWait=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Gfx.WaitForPresentOnGfxThread",1);targetWait=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"WaitForTargetFPS",1);}
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--profile-frame")>=0){var handles=new List<ProfilerRecorderHandle>();ProfilerRecorderHandle.GetAvailable(handles);foreach(var handle in handles){var description=ProfilerRecorderHandle.GetDescription(handle);string name=description.Name;if(name.IndexOf("Wait",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("PlayerLoop",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("Update",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("Present",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("Render",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("Sleep",StringComparison.OrdinalIgnoreCase)>=0){if(!frameProbes.ContainsKey(name))frameProbes.Add(name,new ProfilerRecorder(handle,1));}}foreach(var item in frameProbes)item.Value.Start();}
   process=Process.GetCurrentProcess();clock=Stopwatch.StartNew();lastCpu=process.TotalProcessorTime.TotalSeconds;
   Folder=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Measurements",DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+process.Id);
   try {
    Directory.CreateDirectory(Folder);
    File.WriteAllText(Path.Combine(Folder,"machine.json"),JsonUtility.ToJson(new Machine {unity=Application.unityVersion,cpu=SystemInfo.processorType,gpu=SystemInfo.graphicsDeviceName,graphicsApi=SystemInfo.graphicsDeviceType.ToString(),os=SystemInfo.operatingSystem,logicalCores=Environment.ProcessorCount,systemMemoryMB=SystemInfo.systemMemorySize,gpuMemoryMB=SystemInfo.graphicsMemorySize,refreshHz=Screen.currentResolution.refreshRateRatio.value,note="Standalone measurements. First 10 seconds are warm-up. CPU normalized over all logical processors. Native Windows memory counters. Frame intervals include frame cap waiting. GPU utilization and power are NOT measured by this file."},true));
    csv=new StreamWriter(Path.Combine(Folder,"performance.csv"));
    csv.WriteLine("elapsed_s,warmup,target_fps,actual_fps,frame_p95_ms,cpu_machine_percent,working_set_mb,private_mb,unity_allocated_mb,unity_reserved_mb,managed_mb,width,height,transparent,pet_height_px,render_height_px,size_dip,dpi,asset,focused,visible,minimized,present_wait_ms,target_wait_ms,engine_target_fps,rig_ms,placement_ms");
   } catch(Exception e) {UnityEngine.Debug.LogWarning("Cannot create performance log: "+e.Message);Status="Log unavailable";}
  }
  void Update() {
   frames++;frameIntervals.Add(Time.unscaledDeltaTime*1000);
   double now=clock.Elapsed.TotalSeconds,elapsed=now-lastWall;
   if(elapsed<1)return;
   if(now>10&&!frameProbeSaved&&frameProbes.Count>0){frameProbeSaved=true;var lines=new List<string>();foreach(var item in frameProbes)lines.Add(item.Value.LastValue+" "+item.Key);File.WriteAllLines(Path.Combine(Folder,"frame-markers.txt"),lines);}
   process.Refresh();double cpu=process.TotalProcessorTime.TotalSeconds;
   CpuPercent=Math.Max(0,(cpu-lastCpu)/elapsed/Environment.ProcessorCount*100);
   Fps=(float)(frames/elapsed);ReadMemory(out double working,out double privateMB);WorkingMB=working;
   frameIntervals.Sort();P95Ms=frameIntervals[Mathf.Clamp(Mathf.CeilToInt(frameIntervals.Count*.95f)-1,0,frameIntervals.Count-1)];
   if(csv!=null) {
    var values=new object[]{now,now<10?1:0,controller.TargetFps,Fps,P95Ms,CpuPercent,WorkingMB,privateMB,Profiler.GetTotalAllocatedMemoryLong()/1048576.0,Profiler.GetTotalReservedMemoryLong()/1048576.0,GC.GetTotalMemory(false)/1048576.0,Screen.width,Screen.height,controller.WindowPreview?0:1,controller.desktop.PetBounds.Height,controller.Picture.height,controller.desktop.Size,controller.desktop.Dpi,controller.Asset};
    csv.WriteLine(string.Join(",",Array.ConvertAll(values,v=>Convert.ToString(v,CultureInfo.InvariantCulture)))+","+(Application.isFocused?1:0)+","+(Native.IsWindowVisible(controller.desktop.Handle)?1:0)+","+(Native.IsIconic(controller.desktop.Handle)?1:0)+","+(presentWait.Valid?presentWait.LastValue/1000000.0:0).ToString(CultureInfo.InvariantCulture)+","+(targetWait.Valid?targetWait.LastValue/1000000.0:0).ToString(CultureInfo.InvariantCulture)+","+Application.targetFrameRate+","+controller.LastRigMs.ToString(CultureInfo.InvariantCulture)+","+controller.LastPlacementMs.ToString(CultureInfo.InvariantCulture));csv.Flush();
    Status=now<10?"Warming up":"Recording";
   }
   if(controller.TestMode&&now>=3 && now-elapsed<3)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"unity-preview.png"));
   lastWall=now;lastCpu=cpu;frames=0;frameIntervals.Clear();
  }
  void OnDestroy(){csv?.Dispose();process?.Dispose();presentWait.Dispose();targetWait.Dispose();foreach(var item in frameProbes)item.Value.Dispose();}
 }
}

