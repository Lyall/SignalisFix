using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using BepInEx.Configuration;
using UnityEngine;
using BepInEx.Logging;

using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Events;

using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System;

namespace SignalisFix
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class SignalisFix : BasePlugin
    {
        // Custom Resolution
        public static ConfigEntry<bool> bCustomResolution;
        public static ConfigEntry<float> fDesiredResolutionX;
        public static ConfigEntry<float> fDesiredResolutionY;
        public static ConfigEntry<int> iWindowMode;

        // Features
        public static ConfigEntry<bool> bUltrawideFixes;
        public static ConfigEntry<bool> bIntroSkip;
        public static ConfigEntry<bool> bRadioStutterFix;

        internal static new ManualLogSource Log;

        public override void Load()
        {
            Log = base.Log;
            // Plugin startup logic
            Log.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded!");

            // Custom Resolution
            bCustomResolution = Config.Bind("Set Custom Resolution",
                                "CustomResolution",
                                 false, // Game resolution options should suffice.
                                "Set to true to enable the custom resolution below.");

            fDesiredResolutionX = Config.Bind("Set Custom Resolution",
                               "ResolutionWidth",
                               (float)Display.main.systemWidth, // Set default to display width so we don't leave an unsupported resolution as default.
                               "Set desired resolution width.");

            fDesiredResolutionY = Config.Bind("Set Custom Resolution",
                                "ResolutionHeight",
                                (float)Display.main.systemHeight, // Set default to display height so we don't leave an unsupported resolution as default.
                                "Set desired resolution height.");

            iWindowMode = Config.Bind("Set Custom Resolution",
                                "WindowMode",
                                (int)1,
                                new ConfigDescription("Set window mode. 1 = Fullscreen, 2 = Borderless, 3 = Windowed.",
                                new AcceptableValueRange<int>(1, 3)));

            // Features
            bUltrawideFixes = Config.Bind("General",
                                "UltrawideFixes",
                                true,
                                "Set to true to enable ultrawide fixes.");

            bIntroSkip = Config.Bind("General",
                                "IntroSkip",
                                 true,
                                "Skip intro logos.");

            bRadioStutterFix = Config.Bind("General",
                                "RadioStutterFix",
                                true,
                                "Fix microstuttering when the radio is turned on.");

            if (bCustomResolution.Value)
            {
                var __0 = (int)fDesiredResolutionX.Value;
                var __1 = (int)fDesiredResolutionY.Value;
                var __3 = 0; // Default to highest refresh rate

                var fullscreenMode = iWindowMode.Value switch
                {
                    1 => FullScreenMode.ExclusiveFullScreen,
                    2 => FullScreenMode.FullScreenWindow,
                    3 => FullScreenMode.Windowed,
                    _ => FullScreenMode.ExclusiveFullScreen,
                };

                Screen.SetResolution(__0, __1, fullscreenMode, __3);
                Log.LogInfo($"Custom Resolution: Set resolution {__0}x{__1}@{__3}hz. Fullscreen = {fullscreenMode}.");
                Harmony.CreateAndPatchAll(typeof(CustomResolutionPatch));
            }

            if (bUltrawideFixes.Value)
            {
                Harmony.CreateAndPatchAll(typeof(UltrawidePatch));
            }

            if (bIntroSkip.Value)
            {
                Harmony.CreateAndPatchAll(typeof(IntroSkipPatch));
            }

            if (bRadioStutterFix.Value)
            {
                Harmony.CreateAndPatchAll(typeof(RadioStutterFixPatch));
            }

            SceneManager.sceneLoaded += (UnityAction<Scene, LoadSceneMode>)OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Set all cameras background color to black
            foreach (var camera in Camera.allCameras)
            {
                camera.backgroundColor = Color.black;
            }
        }

        [HarmonyPatch]
        [HarmonyPriority(1)]
        public class CustomResolutionPatch
        {
            // Apply custom resolution
            [HarmonyPatch(typeof(UnityEngine.Screen), nameof(UnityEngine.Screen.SetResolution), new Type[] { typeof(int), typeof(int), typeof(bool), typeof(int) })]
            [HarmonyPrefix]
            public static bool CustomRes(UnityEngine.Screen __instance, ref int __0, ref int __1, ref bool __2, ref int __3)
            {
                Log.LogInfo($"Skipped: Set resolution {__0}x{__1}@{__3}hz. Fullscreen = {__2}.");
                return false;
            }
        }

        [HarmonyPatch]
        [HarmonyPriority(2)]
        public class UltrawidePatch
        {
            // Aspect Ratio
            public static float DefaultAspectRatio = (float)16 / 9;
            public static float NewAspectRatio = (float)Screen.width / (float)Screen.height;
            public static float AspectMultiplier = NewAspectRatio / DefaultAspectRatio;

            public static float NewHorFloat = 640 * AspectMultiplier;
            public static int NewHor = (int)Mathf.CeilToInt(NewHorFloat);

            // Update scaling on res change. Allows it to be dynamic.
            [HarmonyPatch(typeof(Screen), nameof(UnityEngine.Screen.SetResolution), new Type[] { typeof(int), typeof(int), typeof(bool), typeof(int) })]
            [HarmonyPatch(typeof(Screen), nameof(UnityEngine.Screen.SetResolution), new Type[] { typeof(int), typeof(int), typeof(FullScreenMode), typeof(int) })] // Custom Resolution
            [HarmonyPostfix]
            public static void UpdateScaling(ref int __0, ref int __1)
            {
                if (!bCustomResolution.Value)
                {
                    NewAspectRatio = (float)__0 / (float)__1;
                    AspectMultiplier = NewAspectRatio / DefaultAspectRatio;

                    NewHorFloat = 640 * AspectMultiplier;
                    NewHor = (int)Mathf.CeilToInt(NewHorFloat);

                    Log.LogInfo($"Current res = {__0}x{__1}.");
                }

                if (NewAspectRatio > DefaultAspectRatio)
                {
                    ScalingManager.scalingType = ScalingManager.ScalingType.distort;

                    List<Camera> cameras = new List<Camera>();
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var s = SceneManager.GetSceneAt(i);
                        if (s.isLoaded)
                        {
                            var allGameObjects = s.GetRootGameObjects();
                            for (int j = 0; j < allGameObjects.Length; j++)
                            {
                                var go = allGameObjects[j];
                                cameras.AddRange(go.GetComponentsInChildren<Camera>(true));
                            }
                        }
                    }

                    foreach (Camera cam in cameras)
                    {
                        if (cam.targetTexture != null && cam.targetTexture.name == "MainScreen")
                        {
                            RenderTexture old = cam.targetTexture;
                            old.Release();
                            old.width = NewHor;
                            old.height = 360;
                            cam.ResetAspect();
                            cam.backgroundColor = Color.black;

                            Log.LogInfo($"Released and resized render texture for MainScreen ({NewHor}x360).");
                        }
                    }

                    var diagcam = GameObject.Find("Diag/Effects Camera").GetComponent<Camera>();
                    diagcam.aspect = NewAspectRatio;
                    diagcam.backgroundColor = Color.black;
                    Log.LogInfo($"Adjust Diag/Effects aspect ratio.");
                }       
            }

            // Release and resize Enemy FX Camera render texture
            [HarmonyPatch(typeof(EnemyManager), nameof(EnemyManager.OnEnable))]
            [HarmonyPostfix]
            public static void EnemyFXFix()
            {  
                if (NewAspectRatio > DefaultAspectRatio)
                {
                    var enemyFX = GameObject.Find("Enemy FX Camera").GetComponent<Camera>();

                    if (enemyFX.targetTexture != null)
                    {
                        RenderTexture enemyrt = enemyFX.targetTexture;
                        enemyrt.Release();
                        enemyrt.width = NewHor;
                        enemyrt.height = 360;
                        enemyFX.ResetAspect();
                        Log.LogInfo($"Released and resized render texture for Enemy FX Camera.");
                    }   
                }
            }

            // Fix fotos
            [HarmonyPatch(typeof(EideticModule), nameof(EideticModule.OnEnable))]
            [HarmonyPostfix]
            public static void EnemyFXFix(EideticModule __instance)
            {
                if (NewAspectRatio > DefaultAspectRatio)
                {
                    var quad = __instance._camera.transform.GetChild(0);
                    var quadtrans = quad.GetComponent<Transform>();

                    if (quad && quadtrans.localScale.x == 64)
                    {
                        Vector3 quadscale = quad.localScale;
                        quadscale.x *= AspectMultiplier;
                        quadtrans.localScale = quadscale;
                       Log.LogInfo($"Rescaled foto camera quad.");
                    }
                }
            }

            // Adjust size of input canvas during "Events"
            [HarmonyPatch(typeof(EventScreen3DCam), nameof(EventScreen3DCam.OnEnable))]
            [HarmonyPostfix]
            public static void InputFix()
            {
                if (NewAspectRatio > DefaultAspectRatio)
                {
                    var pivot = GameObject.Find("EventUICanvas/Pivot").GetComponent<RectTransform>();
                    if (pivot && pivot.gameObject.transform.localScale.x == (float)640)
                    {
                        Vector3 pivotscale = pivot.gameObject.transform.localScale;
                        pivotscale.x *= AspectMultiplier;
                        pivot.gameObject.transform.localScale = pivotscale;

                        Vector3 pivotpos = pivot.gameObject.transform.localPosition;
                        pivotpos.x *= AspectMultiplier;
                        pivot.gameObject.transform.localPosition = pivotpos;

                        Log.LogInfo($"Rescaled input transform.");
                    }
                }
            }

            // Resize black bars in skippable cutscenes
            [HarmonyPatch(typeof(SkippableCutscene), nameof(SkippableCutscene.Check))]
            [HarmonyPostfix]
            public static void CutsceneBlackBars(SkippableCutscene __instance)
            {
                if (NewAspectRatio > DefaultAspectRatio)
                {
                    List<SpriteRenderer> spriterenderers = new List<SpriteRenderer>();
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var s = SceneManager.GetSceneAt(i);
                        if (s.isLoaded)
                        {
                            var allGameObjects = s.GetRootGameObjects();
                            for (int j = 0; j < allGameObjects.Length; j++)
                            {
                                var go = allGameObjects[j];
                                spriterenderers.AddRange(go.GetComponentsInChildren<SpriteRenderer>(true));
                            }
                        }
                    }

                    foreach (SpriteRenderer spriterender in spriterenderers)
                    {
                        if (spriterender != null && spriterender.sprite != null && spriterender.sprite.name == "ultrawide_bars")
                        {
                            spriterender.gameObject.transform.localScale = new Vector3((float)1 * AspectMultiplier, (float)1, (float)1);
                            Log.LogInfo($"Resized ultrawide bars.");
                        }

                    }
                }  
            }

            // Resize black bars in cutscenes
            [HarmonyPatch(typeof(BlackBars), nameof(BlackBars.On))]
            [HarmonyPatch(typeof(BlackBars), nameof(BlackBars.FadeIn), new Type[] { } )]
            [HarmonyPatch(typeof(BlackBars), nameof(BlackBars.FadeIn), new Type[] { typeof(float) })]
            [HarmonyPatch(typeof(BlackBars), nameof(BlackBars.fadeIn), new Type[] { typeof(float) })]
            [HarmonyPostfix]
            public static void BlackBarsFix(BlackBars __instance)
            {
                if (NewAspectRatio > DefaultAspectRatio)
                {
                    if (BlackBars.instance != null)
                    {
                        var topbar = BlackBars.instance.barTop.sizeDelta;
                        var botbar = BlackBars.instance.barBottom.sizeDelta;

                        if (topbar.x == 650 && botbar.x == 650)
                        {
                            topbar.x *= AspectMultiplier;
                            botbar.x *= (float)1 * AspectMultiplier;

                            BlackBars.instance.barTop.sizeDelta = topbar;
                            BlackBars.instance.barBottom.sizeDelta = botbar;
                        }
                    }
                }    
            }

            // Resize white fades/letterboxing
            [HarmonyPatch(typeof(MainFader), nameof(MainFader.OnEnable))]
            [HarmonyPostfix]
            public static void FadesFix(MainFader __instance)
            {
                if (NewAspectRatio > DefaultAspectRatio)
                {
                    List<Image> images = new List<Image>();
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var s = SceneManager.GetSceneAt(i);
                        if (s.isLoaded)
                        {
                            var allGameObjects = s.GetRootGameObjects();
                            for (int j = 0; j < allGameObjects.Length; j++)
                            {
                                var go = allGameObjects[j];
                                images.AddRange(go.GetComponentsInChildren<Image>(true));
                            }
                        }
                    }

                    foreach (Image image in images)
                    {
                        if (image != null && image.sprite != null && image.sprite.name == "ultrawide_bars" || image != null && image.sprite != null && image.sprite.name == "WhitePixel")
                        {
                            image.gameObject.transform.localScale = new Vector3((float)1 * AspectMultiplier, (float)1, (float)1);
                            Log.LogInfo($"Resized ultrawide bars and or white overlay.");
                        }

                    }
                }
            }
        }

        [HarmonyPatch]
        public class IntroSkipPatch
        {
            // Skip intro cards
            [HarmonyPatch(typeof(OpeningCards), nameof(OpeningCards.Start))]
            [HarmonyPostfix]
            public static void IntroSkip(OpeningCards __instance)
            {
                __instance.Skip();
                Log.LogInfo($"Skipped intro.");
            }
        }

        [HarmonyPatch]
        public class RadioStutterFixPatch
        {
            private const int FMOD_OK = 0;
            private const int FMOD_ERR_INVALID_HANDLE = 30;
            private const int FMOD_DSP_TYPE_FFT = 29;
            private const int FMOD_DSP_FFT_WINDOWSIZE = 0;
            private const int FMOD_DSP_FFT_WINDOWTYPE = 1;
            private const int FMOD_DSP_FFT_SPECTRUMDATA = 2;
            private const int FMOD_CHANNELCONTROL_DSP_TAIL = -3;
            private const int FftWindowSize = 512;
            private const float RetryInterval = 0.1f;
            private const float ValidateInterval = 1.0f;

            private sealed class RadioFftState
            {
                public IntPtr Bus, Group, Dsp;
                public bool BusLocked;
                public float NextRetry, NextValidate;
            }

            private static readonly Dictionary<IntPtr, RadioFftState> States = new();
            private static readonly Dictionary<IntPtr, int> BusLockRefs = new();
            private static MethodInfo isInitGetter, coreGetter, studioGetter, windowTypeGetter;
            private static FieldInfo coreHandleField, studioHandleField;
            private static bool warnedMissingFmod;

            [DllImport("fmodstudio")] private static extern int FMOD5_System_CreateDSPByType(IntPtr system, int type, out IntPtr dsp);
            [DllImport("fmodstudio")] private static extern int FMOD5_DSP_SetParameterInt(IntPtr dsp, int index, int value);
            [DllImport("fmodstudio")] private static extern int FMOD5_DSP_GetParameterData(IntPtr dsp, int index, out IntPtr data, out uint length, IntPtr valuestr, int valuestrlen);
            [DllImport("fmodstudio")] private static extern int FMOD5_DSP_Release(IntPtr dsp);
            [DllImport("fmodstudio")] private static extern int FMOD5_ChannelGroup_AddDSP(IntPtr channelgroup, int index, IntPtr dsp);
            [DllImport("fmodstudio")] private static extern int FMOD5_ChannelGroup_RemoveDSP(IntPtr channelgroup, IntPtr dsp);
            [DllImport("fmodstudio")] private static extern int FMOD5_ChannelGroup_GetDSPIndex(IntPtr channelgroup, IntPtr dsp, out int index);
            [DllImport("fmodstudio")] private static extern int FMOD_Studio_System_GetBus(IntPtr system, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr bus);
            [DllImport("fmodstudio")] private static extern int FMOD_Studio_Bus_GetChannelGroup(IntPtr bus, out IntPtr group);
            [DllImport("fmodstudio")] private static extern int FMOD_Studio_Bus_LockChannelGroup(IntPtr bus);
            [DllImport("fmodstudio")] private static extern int FMOD_Studio_Bus_UnlockChannelGroup(IntPtr bus);

            private static bool EnsureFmodBindings()
            {
                if (coreHandleField != null && studioHandleField != null)
                    return true;

                Type rm = AccessTools.TypeByName("FMODUnity.RuntimeManager") ?? AccessTools.TypeByName("Il2CppFMODUnity.RuntimeManager");
                if (rm == null)
                {
                    try { var asm = Assembly.Load("FMODUnity"); rm = asm?.GetType("FMODUnity.RuntimeManager") ?? asm?.GetType("Il2CppFMODUnity.RuntimeManager"); }
                    catch { }
                }
                if (rm != null)
                {
                    isInitGetter = AccessTools.PropertyGetter(rm, "IsInitialized");
                    coreGetter = AccessTools.PropertyGetter(rm, "CoreSystem");
                    studioGetter = AccessTools.PropertyGetter(rm, "StudioSystem");
                    coreHandleField = coreGetter != null ? AccessTools.Field(coreGetter.ReturnType, "handle") : null;
                    studioHandleField = studioGetter != null ? AccessTools.Field(studioGetter.ReturnType, "handle") : null;
                    windowTypeGetter ??= AccessTools.PropertyGetter(typeof(RadioManager), "windowType");
                }
                if (coreHandleField != null && studioHandleField != null)
                    return true;

                if (!warnedMissingFmod)
                {
                    warnedMissingFmod = true;
                    Log.LogWarning("RadioStutterFix: Could not resolve FMODUnity.RuntimeManager handles; falling back to original radio FFT.");
                }
                return false;
            }

            private static bool TryGetFmodSystems(out IntPtr core, out IntPtr studio)
            {
                core = studio = IntPtr.Zero;
                if (isInitGetter != null && !(bool)isInitGetter.Invoke(null, null))
                    return false;
                core = (IntPtr)coreHandleField.GetValue(coreGetter.Invoke(null, null));
                studio = (IntPtr)studioHandleField.GetValue(studioGetter.Invoke(null, null));
                return core != IntPtr.Zero && studio != IntPtr.Zero;
            }

            private static bool AcquireBusLock(IntPtr bus)
            {
                if (BusLockRefs.TryGetValue(bus, out int refs)) { BusLockRefs[bus] = refs + 1; return true; }
                if (FMOD_Studio_Bus_LockChannelGroup(bus) != FMOD_OK) return false;
                BusLockRefs[bus] = 1;
                return true;
            }

            private static void ReleaseBusLock(IntPtr bus, bool unlockNative)
            {
                if (!BusLockRefs.TryGetValue(bus, out int refs)) return;
                if (refs > 1) { BusLockRefs[bus] = refs - 1; return; }
                BusLockRefs.Remove(bus);
                if (unlockNative) FMOD_Studio_Bus_UnlockChannelGroup(bus);
            }

            private static void Release(RadioManager manager, bool clearSamples)
            {
                if (manager == null || manager.Pointer == IntPtr.Zero || !States.Remove(manager.Pointer, out var state))
                    return;

                manager.init = false;
                manager.lastRequest = 0f;
                if (clearSamples && manager.samples != null)
                    manager.samples.AsSpan().Clear();

                bool fmodAlive = TryGetFmodSystems(out _, out _);
                if (fmodAlive && state.Dsp != IntPtr.Zero)
                {
                    if (state.Group != IntPtr.Zero)
                        FMOD5_ChannelGroup_RemoveDSP(state.Group, state.Dsp);
                    FMOD5_DSP_Release(state.Dsp);
                }
                if (state.BusLocked && state.Bus != IntPtr.Zero)
                    ReleaseBusLock(state.Bus, fmodAlive);
            }

            private static bool TryAttach(RadioManager manager, RadioFftState state, float now)
            {
                if (now < state.NextRetry) return false;
                state.NextRetry = now + RetryInterval;

                if (!TryGetFmodSystems(out IntPtr core, out IntPtr studio) ||
                    string.IsNullOrEmpty(manager.bus) ||
                    FMOD_Studio_System_GetBus(studio, manager.bus, out IntPtr bus) != FMOD_OK ||
                    bus == IntPtr.Zero)
                    return false;

                if (!state.BusLocked || state.Bus != bus)
                {
                    if (state.BusLocked && state.Bus != IntPtr.Zero)
                        ReleaseBusLock(state.Bus, unlockNative: true);
                    state.Bus = IntPtr.Zero;
                    state.BusLocked = false;
                    if (!AcquireBusLock(bus))
                        return false;
                    state.Bus = bus;
                    state.BusLocked = true;
                }

                if (FMOD_Studio_Bus_GetChannelGroup(bus, out IntPtr group) != FMOD_OK || group == IntPtr.Zero ||
                    FMOD5_System_CreateDSPByType(core, FMOD_DSP_TYPE_FFT, out IntPtr dsp) != FMOD_OK || dsp == IntPtr.Zero)
                    return false;

                int windowType = windowTypeGetter != null ? Convert.ToInt32(windowTypeGetter.Invoke(manager, null)) : 0;
                if (FMOD5_DSP_SetParameterInt(dsp, FMOD_DSP_FFT_WINDOWTYPE, windowType) != FMOD_OK ||
                    FMOD5_DSP_SetParameterInt(dsp, FMOD_DSP_FFT_WINDOWSIZE, FftWindowSize) != FMOD_OK ||
                    FMOD5_ChannelGroup_AddDSP(group, FMOD_CHANNELCONTROL_DSP_TAIL, dsp) != FMOD_OK)
                {
                    FMOD5_DSP_Release(dsp);
                    return false;
                }

                state.Group = group;
                state.Dsp = dsp;
                state.NextValidate = now + ValidateInterval;
                manager.init = true;
                return true;
            }

            private static bool ReadSpectrum(RadioManager manager, RadioFftState state)
            {
                int result = FMOD5_DSP_GetParameterData(state.Dsp, FMOD_DSP_FFT_SPECTRUMDATA, out IntPtr data, out uint dataLen, IntPtr.Zero, 0);
                if (result == FMOD_ERR_INVALID_HANDLE) return false;
                if (result != FMOD_OK || data == IntPtr.Zero || dataLen < (uint)(8 + IntPtr.Size) || manager.samples == null)
                    return true;

                int length = Marshal.ReadInt32(data, 0);
                int numChannels = Marshal.ReadInt32(data, 4);
                IntPtr channel0 = Marshal.ReadIntPtr(data, 8);
                if (length <= 0 || numChannels <= 0 || channel0 == IntPtr.Zero)
                    return true;

                var samples = manager.samples.AsSpan();
                CopyScaledSpectrum(channel0, samples, Math.Min(length, samples.Length));
                return true;
            }

            private static unsafe void CopyScaledSpectrum(IntPtr channel0, Span<float> samples, int count)
            {
                var spectrum = new ReadOnlySpan<float>((void*)channel0, count);
                for (int i = 0; i < count; i++)
                    samples[i] = spectrum[i] * 20f;
            }

            [HarmonyPatch(typeof(RadioManager), nameof(RadioManager.ClearDSP))]
            [HarmonyPrefix]
            public static bool ClearDSP(RadioManager __instance)
            {
                if (!EnsureFmodBindings()) return true;
                Release(__instance, clearSamples: false);
                return false;
            }

            [HarmonyPatch(typeof(RadioManager), nameof(RadioManager.OnDisable))]
            [HarmonyPostfix]
            public static void OnDisable(RadioManager __instance)
            {
                if (EnsureFmodBindings()) Release(__instance, clearSamples: false);
            }

            // Keep a single persistent FFT DSP, avoid StudioSystem.flushCommands(), and copy spectrum data without per-frame allocations.
            [HarmonyPatch(typeof(RadioManager), nameof(RadioManager.getFFT))]
            [HarmonyPrefix]
            public static bool GetFFT(RadioManager __instance)
            {
                if (__instance == null || __instance.Pointer == IntPtr.Zero) return false;
                if (!EnsureFmodBindings()) return true;

                IntPtr ptr = __instance.Pointer;
                float now = Time.unscaledTime;
                if (States.TryGetValue(ptr, out var state) && state.Dsp != IntPtr.Zero && now >= state.NextValidate)
                {
                    if (FMOD5_ChannelGroup_GetDSPIndex(state.Group, state.Dsp, out _) != FMOD_OK)
                    {
                        Release(__instance, clearSamples: true);
                        state = null;
                    }
                    else
                    {
                        state.NextValidate = now + ValidateInterval;
                    }
                }

                state ??= States[ptr] = new RadioFftState();
                if (state.Dsp == IntPtr.Zero && !TryAttach(__instance, state, now))
                    return false;

                if (!ReadSpectrum(__instance, state))
                    Release(__instance, clearSamples: true);

                return false;
            }
        }
    }
}