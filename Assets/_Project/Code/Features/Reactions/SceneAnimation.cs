using System;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    [DisallowMultipleComponent]
    public sealed class SceneAnimation : MonoBehaviour, IObjectStateParticipant
    {
        [SerializeField] private SceneAnimationTrack[] tracks;
        private float elapsed;
        private float duration;
        private bool targetCompleted;
        public bool IsPlaying { get; private set; }
        public bool IsComplete { get; private set; }
        public string StateKey => "scene-animation";

        // Сохраняем конечное состояние уже при запуске, чтобы загрузка не повторяла действие.
        public string CaptureState() => targetCompleted ? "complete" : "initial";
        public void RestoreState(string state) => RestorePose(state == "complete");

        public void Play()
        {
            if (IsPlaying || IsComplete) return;
            ValidateTracks();
            elapsed = 0;
            targetCompleted = true;
            IsPlaying = true;
            Sample(0);
            GetComponent<ObjectStateTracker>()?.Capture();
            if (duration == 0) RestorePose(true);
        }

        // Используется загрузкой сохранения и чекпоинтами без повторного проигрывания.
        public void RestorePose(bool completed)
        {
            ValidateTracks();
            IsPlaying = false;
            targetCompleted = completed;
            IsComplete = completed;
            elapsed = completed ? duration : 0;
            Sample(elapsed);
            Physics.SyncTransforms();
        }

        private void Update()
        {
            if (!IsPlaying) return;
            elapsed = Mathf.Min(elapsed + Time.deltaTime, duration);
            Sample(elapsed);
            if (elapsed < duration) return;
            IsPlaying = false;
            IsComplete = true;
            Physics.SyncTransforms();
        }

        private void Sample(float time)
        {
            foreach (SceneAnimationTrack track in tracks)
                track.clip.SampleAnimation(track.target.gameObject, Mathf.Min(time, track.clip.length));
        }

        private void ValidateTracks()
        {
            if (tracks == null || tracks.Length == 0)
                throw new InvalidOperationException("Не назначены клипы анимации: " + name);
            duration = 0;
            foreach (SceneAnimationTrack track in tracks)
            {
                if (track == null || track.target == null || track.clip == null)
                    throw new InvalidOperationException("Не назначен объект или клип анимации: " + name);
                duration = Mathf.Max(duration, track.clip.length);
            }
        }
    }
}
