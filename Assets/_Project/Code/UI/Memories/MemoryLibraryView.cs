using R3;
using System;
using System.Collections.Generic;
using Memories.Gameplay.Memories;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    public sealed class MemoryLibraryView : MonoBehaviour
    {
        public Observable<Unit> BackRequested => memoriesBack.OnClickAsObservable();
        private readonly Subject<string> memoryRequested = new Subject<string>();
        public Observable<string> MemoryRequested => memoryRequested;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button[] cards;
        [SerializeField] private TextMeshProUGUI[] cardTitles;
        [SerializeField] private RawImage[] cardCovers;
        [SerializeField] private Button memoriesBack, previousPage, nextPage;
        [SerializeField] private TextMeshProUGUI memoryPageLabel, emptyMemories;
        private IReadOnlyList<MemoryCollection.FoundMemory> foundMemories;
        private int memoryPage;
        private const int MemoriesPerPage = 4;
        private void Awake()
        {
            memoryRequested.AddTo(this);
            previousPage.OnClickAsObservable().Subscribe(_ => { memoryPage--; RefreshMemories(); }).AddTo(this);
            nextPage.OnClickAsObservable().Subscribe(_ => { memoryPage++; RefreshMemories(); }).AddTo(this);
            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                cards[i].OnClickAsObservable().Subscribe(_ =>
                {
                    int index = memoryPage * MemoriesPerPage + slot;
                    if (foundMemories != null && index < foundMemories.Count) memoryRequested.OnNext(foundMemories[index].Id);
                }).AddTo(this);
            }
        }

        public void Show(IReadOnlyList<MemoryCollection.FoundMemory> memories)
        {
            foundMemories = memories;
            panel.SetActive(true);
            RefreshMemories();
        }

        public void Hide() => panel.SetActive(false);

        private void RefreshMemories()
        {
            foreach (Button card in cards) card.gameObject.SetActive(false);
            int count = foundMemories?.Count ?? 0;
            int pages = Mathf.Max(1, (count + MemoriesPerPage - 1) / MemoriesPerPage);
            memoryPage = Mathf.Clamp(memoryPage, 0, pages - 1);
            emptyMemories.gameObject.SetActive(count == 0);
            previousPage.gameObject.SetActive(pages > 1);
            nextPage.gameObject.SetActive(pages > 1);
            previousPage.interactable = memoryPage > 0;
            nextPage.interactable = memoryPage < pages - 1;
            memoryPageLabel.text = count == 0 ? "" : (memoryPage + 1) + " / " + pages;
            Button first = null;
            for (int i = memoryPage * MemoriesPerPage; i < Mathf.Min(count, (memoryPage + 1) * MemoriesPerPage); i++)
            {
                MemoryCollection.FoundMemory memory = foundMemories[i];
                int slot = i % MemoriesPerPage;
                Button card = cards[slot];
                card.gameObject.SetActive(true);
                UiLocalization.SetHeading(cardTitles[slot], StoryLanguage.ResolveMemory(memory.Graph.TitleLocalizationKey, memory.Title));
                RawImage image = cardCovers[slot];
                image.texture = memory.Cover;
                RectTransform cover = image.rectTransform;
                cover.sizeDelta = new Vector2(120, 90);
                if (memory.Cover != null)
                {
                    float ratio = (float)memory.Cover.width / memory.Cover.height;
                    cover.sizeDelta = ratio > 4f / 3 ? new Vector2(120, 120 / ratio) : new Vector2(90 * ratio, 90);
                }
                if (first == null) first = card;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject((first ?? memoriesBack).gameObject);
        }
    }
}
