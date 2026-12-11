using System.Collections.Generic;
using Memories.Contracts;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    public enum GameplayMode { Playing, Paused, Reading, Tester }

    public sealed class GameplayModeState
    {
        private readonly IPauseInput input;
        private readonly LocationMusicManager music;
        private readonly HashSet<object> controlLocks = new HashSet<object>();

        private float previousTimeScale;
        private bool previousAudioPause;

        public bool ControlsBlocked => controlLocks.Count > 0;
        public GameplayMode Mode { get; private set; }

        /// <summary>
        /// Создаётся контейнером VContainer, который передаёт управление паузой ввода.
        /// </summary>
        public GameplayModeState(IPauseInput input, LocationMusicManager music)
        {
            this.input = input;
            this.music = music;
        }

        /// <summary>
        /// Регистрирует блокировку управления от владельца. Повторный вызов для него не добавляет новую блокировку.
        /// </summary>
        public void BlockControls(object owner) => controlLocks.Add(owner);

        /// <summary>
        /// Снимает блокировку указанного владельца, сохраняя блокировки остальных владельцев.
        /// </summary>
        public void ReleaseControls(object owner) => controlLocks.Remove(owner);

        /// <summary>
        /// Входит в указанный режим только из Playing, сохраняя состояние времени и звука.
        /// Приостанавливает ввод и звук; в режиме Reading время продолжает идти для действий сцены.
        /// Возвращает false, если запрошен Playing или уже включён другой режим.
        /// </summary>
        public bool TryEnter(GameplayMode mode)
        {
            if (mode == GameplayMode.Playing || Mode != GameplayMode.Playing) return false;
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            Mode = mode;
            music.SetMode(Mode);
            if (mode != GameplayMode.Reading) Time.timeScale = 0;
            AudioListener.pause = true;
            input.SetPaused(true);
            return true;
        }

        /// <summary>
        /// Переключает режим, только если текущий совпадает с from и оба режима отличаются от Playing.
        /// Не меняет состояние времени, звука и ввода. Возвращает false, если переключение недопустимо.
        /// </summary>
        public bool TrySwitch(GameplayMode from, GameplayMode to)
        {
            if (Mode != from || from == GameplayMode.Playing || to == GameplayMode.Playing) return false;
            Mode = to;
            music.SetMode(Mode);
            return true;
        }

        /// <summary>
        /// Выходит из указанного текущего режима в Playing и восстанавливает сохранённые время и паузу звука.
        /// При restoreControl = false оставляет ввод на паузе. Для несовпадающего режима ничего не делает.
        /// </summary>
        public void Exit(GameplayMode mode, bool restoreControl = true)
        {
            if (Mode != mode || mode == GameplayMode.Playing) return;
            Mode = GameplayMode.Playing;
            music.SetMode(Mode);
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            if (restoreControl) input.SetPaused(false);
        }
    }
}
