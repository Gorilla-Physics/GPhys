// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class Localization : Singleton<Localization>
    {
        public enum Language
        {
            English,
            Spanish,
            Welsh,
            French,
            Russian,
            Hungarian
        }
        public Language CurrentLanguage { get; private set; } = Language.English;

        public void Init()
        {
            if (!PlayerPrefs.HasKey("GPhys_SelectedLanguage"))
            {
                var systemLanguage = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                switch (systemLanguage)
                {
                    case "en":
                        CurrentLanguage = Language.English;
                        break;
                    case "en-GB":
                        CurrentLanguage = Language.English;
                        break;
                    case "es":
                        CurrentLanguage = Language.Spanish;
                        break;
                    case "cy":
                        CurrentLanguage = Language.Welsh;
                        break;
                    case "fr":
                        CurrentLanguage = Language.French;
                        break;
                    case "ru":
                        CurrentLanguage = Language.Russian;
                        break;
                    case "hu":
                        CurrentLanguage = Language.Hungarian;
                        break;
                    default:
                        CurrentLanguage = Language.English; // Fallback 
                        break;
                }
            }
            else
            {
                var savedLang = PlayerPrefs.GetString("GPhys_SelectedLanguage");
                if (Enum.TryParse(savedLang, out Language lang))
                {
                    CurrentLanguage = lang;
                }
                else
                {
                    CurrentLanguage = Language.English; 
                }
            }
        }
        public void SetLanguage(Language language)
        {
            CurrentLanguage = language;
            CaptionsManager.Instance.OnLanguageSwitched(language);
        }
        public Language GetLanguage() => CurrentLanguage;
        public string GetLanguageName()
        {
            string final = "english";
            switch(CurrentLanguage)
            {
                case Language.English:
                    final = "english";
                    break;
                case Language.Spanish:
                    final = "spanish";
                    break;
                case Language.Welsh:
                    final = "welsh";
                    break;
                case Language.French:
                    final = "french";
                    break;
                case Language.Russian:
                    final = "russian";
                    break;
                case Language.Hungarian:
                    final = "hungarian";
                    break;
            }
            return final;
        }
        public string GetLanguageName(Language lang)
        {
            string final = "english";
            switch (lang)
            {
                case Language.English:
                    final = "english";
                    break;
                case Language.Spanish:
                    final = "spanish";
                    break;
                case Language.Welsh:
                    final = "welsh";
                    break;
                case Language.French:
                    final = "french";
                    break;
                case Language.Russian:
                    final = "russian";
                    break;
                case Language.Hungarian:
                    final = "hungarian";
                    break;
            }
            return final;
        }
    }
}
