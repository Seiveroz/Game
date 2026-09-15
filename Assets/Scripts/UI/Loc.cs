// -----------------------------------------------------------------------------
//   Loc.cs — two languages, one game.  Every string in the project lives here.
//
//   The in game UI is drawn with IMGUI, whose built in font cannot shape Arabic
//   script.  PersianText.Shape() converts a Persian sentence into the Arabic
//   presentation forms (the contextual letter shapes) and reverses it so that it
//   reads correctly from right to left on screen.  Native speakers see proper
//   Persian instead of disconnected letters.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FootballLife.UI
{
    public static class Loc
    {
        private const string LangKey = "fl_language";

        // 0 = Persian, 1 = English
        private static int language = -1;

        public static bool IsPersian
        {
            get { if (language < 0) Load(); return language == 0; }
        }

        public static int Language
        {
            get { if (language < 0) Load(); return language; }
            set { language = value; PlayerPrefs.SetInt(LangKey, value); PlayerPrefs.Save(); }
        }

        private static void Load() { language = PlayerPrefs.GetInt(LangKey, 0); }

        public static void Toggle() { Language = IsPersian ? 1 : 0; }

        /// <summary>Pick the string for the current language.</summary>
        public static string T(string fa, string en) { return IsPersian ? PersianText.Shape(fa) : en; }

        /// <summary>Pick the string, already shaped for whichever renderer you use.</summary>
        public static string Raw(string fa, string en) { return IsPersian ? fa : en; }
    }

    public static class PersianText
    {
        // letter -> isolated, final, initial, medial  (0 = the form does not exist)
        private struct Form { public char iso, fin, ini, med; public bool joinsNext; }

        private static readonly Dictionary<char, Form> Table = new Dictionary<char, Form>
        {
            { '\u0621', F('\uFE80', '\0', '\0', '\0') },            // hamza
            { '\u0622', F('\uFE81', '\uFE82', '\0', '\0') },        // alef madda
            { '\u0623', F('\uFE83', '\uFE84', '\0', '\0') },        // alef hamza above
            { '\u0624', F('\uFE85', '\uFE86', '\0', '\0') },        // waw hamza
            { '\u0625', F('\uFE87', '\uFE88', '\0', '\0') },        // alef hamza below
            { '\u0626', F('\uFE89', '\uFE8A', '\uFE8B', '\uFE8C') },// yeh hamza
            { '\u0627', F('\uFE8D', '\uFE8E', '\0', '\0') },        // alef
            { '\u0628', F('\uFE8F', '\uFE90', '\uFE91', '\uFE92') },// beh
            { '\u0629', F('\uFE93', '\uFE94', '\0', '\0') },        // teh marbuta
            { '\u062A', F('\uFE95', '\uFE96', '\uFE97', '\uFE98') },// teh
            { '\u062B', F('\uFE99', '\uFE9A', '\uFE9B', '\uFE9C') },// theh
            { '\u062C', F('\uFE9D', '\uFE9E', '\uFE9F', '\uFEA0') },// jeem
            { '\u062D', F('\uFEA1', '\uFEA2', '\uFEA3', '\uFEA4') },// hah
            { '\u062E', F('\uFEA5', '\uFEA6', '\uFEA7', '\uFEA8') },// khah
            { '\u062F', F('\uFEA9', '\uFEAA', '\0', '\0') },        // dal
            { '\u0630', F('\uFEAB', '\uFEAC', '\0', '\0') },        // thal
            { '\u0631', F('\uFEAD', '\uFEAE', '\0', '\0') },        // reh
            { '\u0632', F('\uFEAF', '\uFEB0', '\0', '\0') },        // zain
            { '\u0633', F('\uFEB1', '\uFEB2', '\uFEB3', '\uFEB4') },// seen
            { '\u0634', F('\uFEB5', '\uFEB6', '\uFEB7', '\uFEB8') },// sheen
            { '\u0635', F('\uFEB9', '\uFEBA', '\uFEBB', '\uFEBC') },// sad
            { '\u0636', F('\uFEBD', '\uFEBE', '\uFEBF', '\uFEC0') },// dad
            { '\u0637', F('\uFEC1', '\uFEC2', '\uFEC3', '\uFEC4') },// tah
            { '\u0638', F('\uFEC5', '\uFEC6', '\uFEC7', '\uFEC8') },// zah
            { '\u0639', F('\uFEC9', '\uFECA', '\uFECB', '\uFECC') },// ain
            { '\u063A', F('\uFECD', '\uFECE', '\uFECF', '\uFED0') },// ghain
            { '\u0641', F('\uFED1', '\uFED2', '\uFED3', '\uFED4') },// feh
            { '\u0642', F('\uFED5', '\uFED6', '\uFED7', '\uFED8') },// qaf
            { '\u0643', F('\uFED9', '\uFEDA', '\uFEDB', '\uFEDC') },// kaf (arabic)
            { '\u0644', F('\uFEDD', '\uFEDE', '\uFEDF', '\uFEE0') },// lam
            { '\u0645', F('\uFEE1', '\uFEE2', '\uFEE3', '\uFEE4') },// meem
            { '\u0646', F('\uFEE5', '\uFEE6', '\uFEE7', '\uFEE8') },// noon
            { '\u0647', F('\uFEE9', '\uFEEA', '\uFEEB', '\uFEEC') },// heh
            { '\u0648', F('\uFEED', '\uFEEE', '\0', '\0') },        // waw
            { '\u0649', F('\uFEEF', '\uFEF0', '\0', '\0') },        // alef maksura
            { '\u064A', F('\uFEF1', '\uFEF2', '\uFEF3', '\uFEF4') },// yeh
            { '\u067E', F('\uFB56', '\uFB57', '\uFB58', '\uFB59') },// peh  (پ)
            { '\u0686', F('\uFB7A', '\uFB7B', '\uFB7C', '\uFB7D') },// tcheh (چ)
            { '\u0698', F('\uFB8A', '\uFB8B', '\0', '\0') },        // jeh  (ژ)
            { '\u06A9', F('\uFB8E', '\uFB8F', '\uFB90', '\uFB91') },// keheh (ک)
            { '\u06AF', F('\uFB92', '\uFB93', '\uFB94', '\uFB95') },// gaf  (گ)
            { '\u06CC', F('\uFBFC', '\uFBFD', '\uFBFE', '\uFBFF') },// farsi yeh (ی)
            { '\u0640', F('\u0640', '\u0640', '\u0640', '\u0640') } // tatweel
        };

        private static Form F(char iso, char fin, char ini, char med)
        {
            Form f;
            f.iso = iso; f.fin = fin; f.ini = ini; f.med = med;
            f.joinsNext = ini != '\0';
            return f;
        }

        private static bool IsArabicLetter(char c)
        {
            return (c >= '\u0620' && c <= '\u064A') || (c >= '\u0660' && c <= '\u06FF');
        }

        private static bool IsLatinOrDigit(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                   || c == '%' || c == '.' || c == ',' || c == '+' || c == '-' || c == '/';
        }

        private static bool CanJoinNext(char c)
        {
            Form f;
            return Table.TryGetValue(c, out f) && f.joinsNext;
        }

        private static bool CanJoinPrevious(char c)
        {
            Form f;
            if (!Table.TryGetValue(c, out f)) return false;
            return f.fin != '\0';
        }

        /// <summary>Turn a Persian sentence into displayable presentation forms.</summary>
        public static string Shape(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            StringBuilder shaped = new StringBuilder(text.Length + 8);

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                // lam + alef becomes the single ligature the script really uses
                if (c == '\u0644' && i + 1 < text.Length && IsAlef(text[i + 1]))
                {
                    bool joinsPrevious = i > 0 && CanJoinNext(text[i - 1]) && CanJoinPrevious(c);
                    shaped.Append(joinsPrevious ? '\uFEFC' : '\uFEFB');
                    i++;
                    continue;
                }

                Form f;
                if (!Table.TryGetValue(c, out f))
                {
                    shaped.Append(c);
                    continue;
                }

                bool prevJoins = i > 0 && CanJoinNext(text[i - 1]);
                bool nextJoins = i + 1 < text.Length && CanJoinPrevious(text[i + 1]) && f.joinsNext;

                char chosen;
                if (prevJoins && nextJoins && f.med != '\0') chosen = f.med;
                else if (prevJoins && f.fin != '\0') chosen = f.fin;
                else if (nextJoins && f.ini != '\0') chosen = f.ini;
                else chosen = f.iso;

                shaped.Append(chosen);
            }

            return ReversePreservingLatin(shaped.ToString());
        }

        private static bool IsAlef(char c)
        {
            return c == '\u0627' || c == '\u0622' || c == '\u0623' || c == '\u0625';
        }

        /// <summary>
        /// The renderer writes left to right, so a right to left sentence has to be
        /// reversed — but numbers and Latin words must stay in their own order.
        /// </summary>
        private static string ReversePreservingLatin(string s)
        {
            char[] arr = s.ToCharArray();
            for (int i = 0, j = arr.Length - 1; i < j; i++, j--)
            {
                char a = arr[i]; arr[i] = arr[j]; arr[j] = a;
            }

            // walk the reversed string and flip back every run of latin / digits
            int start = -1;
            for (int i = 0; i <= arr.Length; i++)
            {
                bool latin = i < arr.Length && IsLatinOrDigit(arr[i]);
                if (latin && start < 0) start = i;
                if (!latin && start >= 0)
                {
                    int lo = start, hi = i - 1;
                    while (lo < hi)
                    {
                        char t = arr[lo]; arr[lo] = arr[hi]; arr[hi] = t;
                        lo++; hi--;
                    }
                    start = -1;
                }
            }
            return new string(arr);
        }

        /// <summary>Persian digits for numbers shown in the Persian UI.</summary>
        public static string Digits(string s)
        {
            if (!Loc.IsPersian) return s;
            char[] arr = s.ToCharArray();
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] >= '0' && arr[i] <= '9') arr[i] = (char)('\u06F0' + (arr[i] - '0'));
            }
            return new string(arr);
        }
    }
}
