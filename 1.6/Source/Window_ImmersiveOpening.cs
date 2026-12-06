using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ImmersiveOpening
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    public class HotSwappableAttribute : Attribute
    {
    }
    [HotSwappable]
    public class Window_ImmersiveOpening : Window
    {
        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        public override float Margin => 0f;

        public override void ExtraOnGUI()
        {
            base.ExtraOnGUI();
            var fullBlack = waitingToStart || waitingForClick;
            if (fullBlack is false && ImmersiveOpeningMod.settings.letterboxing is false) return;
            var overshoot = 200f;
            var screenW = UI.screenWidth;
            var screenH = UI.screenHeight;
            var bar = fullBlack ? 0f : screenH * 0.15f;
            var bottom = Mathf.Min(windowRect.yMax, screenH);
            var right = Mathf.Min(windowRect.xMax, screenW);
            var previous = GUI.color;
            GUI.color = Color.black;
            Widgets.DrawBoxSolid(new Rect(-overshoot, bottom - bar - 1f, screenW + overshoot * 2f, bar + overshoot), Color.black);
            Widgets.DrawBoxSolid(new Rect(-overshoot, -overshoot, screenW + overshoot * 2f, bar + overshoot + Mathf.Max(0f, windowRect.yMin)), Color.black);
            if (fullBlack)
            {
                Widgets.DrawBoxSolid(new Rect(right - 1f, -overshoot, overshoot, screenH + overshoot * 2f), Color.black);
                Widgets.DrawBoxSolid(new Rect(-overshoot, -overshoot, overshoot + 1f + Mathf.Max(0f, windowRect.xMin), screenH + overshoot * 2f), Color.black);
            }
            GUI.color = previous;
        }

        private List<string> sentences;
        private int currentSentenceIndex = -1;
        private float sentenceStartTime;
        private bool waitingForClick;
        private float allDoneTime;
        private SoundDef closeSound;
        private IntVec3 mapCenter;
        private float simulatedTickTimer;
        private bool waitingToStart = true;

        public Window_ImmersiveOpening(List<string> sentences, SoundDef closeSound)
        {
            this.sentences = sentences;
            this.closeSound = closeSound;
            drawInScreenshotMode = true;
            forcePause = true;
            preventCameraMotion = true;
            doWindowBackground = false;
            drawShadow = false;
            doCloseX = false;
            closeOnAccept = false;
            closeOnCancel = false;
            absorbInputAroundWindow = true;
        }

        public override void PreOpen()
        {
            base.PreOpen();
            Root_OnGUI_Patch.isImmersiveOpeningActive = true;
            Find.MusicManagerPlay.disabled = true;
            mapCenter = Find.CurrentMap.Center;
            Find.ScreenshotModeHandler.Active = true;
        }

        private void NextSentence()
        {
            currentSentenceIndex++;
            if (currentSentenceIndex >= sentences.Count)
            {
                waitingForClick = true;
                allDoneTime = Time.realtimeSinceStartup;

                var resetPos = mapCenter.ToVector3Shifted();
                Find.CameraDriver.panner.PanTo(
                    new CameraPanner.Interpolant(resetPos, CameraDriver.StartingSize),
                    new CameraPanner.Interpolant(resetPos, CameraDriver.StartingSize),
                    0f
                );
                return;
            }

            sentenceStartTime = Time.realtimeSinceStartup;

            SurveillanceShiftCompat.PickKeyframes(Find.CurrentMap, mapCenter, out var start, out var end);

            var startPos = start.ToVector3Shifted();
            var endPos = end.ToVector3Shifted();

            Find.CameraDriver.SetRootPosAndSize(startPos, CameraDriver.MinAltitude);
            Find.CameraDriver.panner.PanTo(
                new CameraPanner.Interpolant(startPos, CameraDriver.MinAltitude),
                new CameraPanner.Interpolant(endPos, CameraDriver.MinAltitude),
                ImmersiveOpeningMod.settings.timeBetweenSentences
            );
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();

            simulatedTickTimer += Time.deltaTime;
            while (simulatedTickTimer >= 1f / 60f)
            {
                Find.CurrentMap.windManager.WindManagerTick();
                simulatedTickTimer -= 1f / 60f;
            }

            if (!waitingForClick && !waitingToStart)
            {
                float elapsed = Time.realtimeSinceStartup - sentenceStartTime;
                if (elapsed >= ImmersiveOpeningMod.settings.timeBetweenSentences)
                {
                    NextSentence();
                }
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (waitingToStart)
            {
                Widgets.DrawBoxSolid(inRect, Color.black);
                
                Text.Font = GameFont.Medium;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.white;
                Widgets.Label(inRect, "IO_ClickToBeginOpening".Translate());
                Text.Anchor = TextAnchor.UpperLeft;

                if (Event.current.type == EventType.MouseDown)
                {
                    waitingToStart = false;
                    NextSentence();
                    Event.current.Use();
                }
                return;
            }

            if (!waitingForClick && Event.current.type == EventType.MouseDown)
            {
                NextSentence();
                Event.current.Use();
            }

            if (waitingForClick)
            {
                Widgets.DrawBoxSolid(inRect, Color.black);

                if (Time.realtimeSinceStartup - allDoneTime > 2f)
                {
                    Text.Font = GameFont.Medium;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    GUI.color = Color.white;
                    Widgets.Label(inRect, "IO_ClickToStart".Translate());
                    Text.Anchor = TextAnchor.UpperLeft;
                }

                if (Event.current.type == EventType.MouseDown)
                {
                    Close();
                    Event.current.Use();
                }
                return;
            }

            float elapsed = Time.realtimeSinceStartup - sentenceStartTime;
            float fadeTime = 1f;
            float blackScreenAlpha = 0f;

            if (elapsed < fadeTime)
            {
                blackScreenAlpha = 1f - (elapsed / fadeTime);
            }

            if (blackScreenAlpha > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, blackScreenAlpha);
                Widgets.DrawBoxSolid(inRect, GUI.color);
            }

            if (ImmersiveOpeningMod.settings.letterboxing)
            {
                GUI.color = Color.black;
                float barHeight = inRect.height * 0.15f;
                Widgets.DrawBoxSolid(new Rect(0f, 0f, inRect.width, barHeight), GUI.color);
                Widgets.DrawBoxSolid(new Rect(0f, inRect.height - barHeight, inRect.width, barHeight), GUI.color);
            }

            GUI.color = new Color(1f, 1f, 1f, 1f - blackScreenAlpha);
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;

            var textRect = new Rect(inRect.width / 6f, inRect.height * 0.8f, inRect.width * 2f / 3f, inRect.height * 0.2f);
            Widgets.Label(textRect, sentences[currentSentenceIndex]);

            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        public override void OnCancelKeyPressed()
        {
            Close();
            Event.current.Use();
        }

        public override void PostClose()
        {
            base.PostClose();
            Root_OnGUI_Patch.isImmersiveOpeningActive = false;
            Root_OnGUI_Patch.Unpatch();

            var resetPos = mapCenter.ToVector3Shifted();
            Find.CameraDriver.panner.PanTo(
                new CameraPanner.Interpolant(resetPos, CameraDriver.StartingSize),
                new CameraPanner.Interpolant(resetPos, CameraDriver.StartingSize),
                0f
            );
            Find.CameraDriver.SetRootPosAndSize(resetPos, CameraDriver.StartingSize);
            Find.MusicManagerPlay.ForceSilenceFor(7f);
            Find.MusicManagerPlay.disabled = false;
            Find.WindowStack.Notify_GameStartDialogClosed();
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            TutorSystem.Notify_Event("GameStartDialogClosed");
            (closeSound ?? SoundDefOf.GameStartSting).PlayOneShotOnCamera();
            Find.ScreenshotModeHandler.Active = false;
        }
    }
}
