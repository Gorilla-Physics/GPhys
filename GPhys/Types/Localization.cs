using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;

namespace GPhys.Types
{
    public class Localization : Singleton<Localization>
    {
        public enum Language
        {
            English,
            Spanish,
            Welsh,
            Russian,
            Hungarian
        }
        public Language CurrentLanguage { get; private set; } = Language.English;

        public void Init()
        {
            // Automatically detect system language and set CurrentLanguage accordingly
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
