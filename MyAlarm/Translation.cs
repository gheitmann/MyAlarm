using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Xml;
using System.Text.RegularExpressions;
using MediaPortal.Configuration;
using MediaPortal.GUI.Library;
using MediaPortal.Localisation;

namespace MyAlarm
{
  public static class Translation
  {
    #region Private variables

    //private static Logger logger = LogManager.GetCurrentClassLogger();
    private static Dictionary<string, string> _translations;
    private static readonly string _path = string.Empty;
    private static readonly DateTimeFormatInfo _info;

    #endregion

    #region Constructor

    static Translation()
    {
      string lang;

      try
      {
        lang = GUILocalizeStrings.GetCultureName(GUILocalizeStrings.CurrentLanguage());
        _info = DateTimeFormatInfo.GetInstance(CultureInfo.CurrentUICulture);
      }
      catch (Exception)
      {
        // when running MovingPicturesConfigTester outside of the MediaPortal directory this happens unfortunately
        // so we grab the active culture name from the system            
        lang = CultureInfo.CurrentUICulture.Name;
        _info = DateTimeFormatInfo.GetInstance(CultureInfo.CurrentUICulture);
      }

      Log.Info("Using language " + lang);

      _path = Config.GetSubFolder(Config.Dir.Language, "MyAlarm");

      if (!System.IO.Directory.Exists(_path))
        System.IO.Directory.CreateDirectory(_path);

      LoadTranslations(lang);
    }

    #endregion

    #region Public Properties

    /// <summary>
    /// Gets the translated strings collection in the active language
    /// </summary>
    public static Dictionary<string, string> Strings
    {
      get
      {
        if (_translations == null)
        {
          _translations = new Dictionary<string, string>();
          Type transType = typeof(Translation);
          FieldInfo[] fields = transType.GetFields(BindingFlags.Public | BindingFlags.Static);
          foreach (FieldInfo field in fields)
          {
            _translations.Add(field.Name, field.GetValue(transType).ToString());
          }
        }
        return _translations;
      }
    }

    #endregion

    #region Public Methods

    public static int LoadTranslations(string lang)
    {
      XmlDocument doc = new XmlDocument();
      Dictionary<string, string> TranslatedStrings = new Dictionary<string, string>();
      string langPath = "";
      try
      {
        langPath = Path.Combine(_path, lang + ".xml");
        doc.Load(langPath);
      }
      catch (Exception e)
      {
        if (lang == "en")
          return 0; // otherwise we are in an endless loop!

        if (e.GetType() == typeof(FileNotFoundException))
          Log.Warn("Cannot find translation file {0}.  Failing back to English", langPath);
        else
        {
          Log.Error("Error in translation xml file: {0}. Failing back to English", lang);
          Log.Error(e);
        }

        return LoadTranslations("en");
      }
      foreach (XmlNode stringEntry in doc.DocumentElement.ChildNodes)
      {
        if (stringEntry.NodeType == XmlNodeType.Element)
          try
          {
            TranslatedStrings.Add(stringEntry.Attributes.GetNamedItem("Field").Value, stringEntry.InnerText);
          }
          catch (Exception ex)
          {
            Log.Error("Error in Translation Engine");
            Log.Error(ex);
          }
      }

      Type TransType = typeof(Translation);
      FieldInfo[] fieldInfos = TransType.GetFields(BindingFlags.Public | BindingFlags.Static);
      foreach (FieldInfo fi in fieldInfos)
      {
        if (TranslatedStrings != null && TranslatedStrings.ContainsKey(fi.Name))
          TransType.InvokeMember(fi.Name, BindingFlags.SetField, null, TransType, new object[] { TranslatedStrings[fi.Name] });
        else
          Log.Info("Translation not found for field: {0}.  Using hard-coded English default.", fi.Name);
      }
      return TranslatedStrings.Count;
    }

    public static string GetByName(string name)
    {
      if (!Strings.ContainsKey(name))
        return name;

      return Strings[name];
    }

    public static string GetByName(string name, params object[] args)
    {
      return String.Format(GetByName(name), args);
    }

    /// <summary>
    /// Takes an input string and replaces all ${named} variables with the proper translation if available
    /// </summary>
    /// <param name="input">a string containing ${named} variables that represent the translation keys</param>
    /// <returns>translated input string</returns>
    public static string ParseString(string input)
    {
      Regex replacements = new Regex(@"\$\{([^\}]+)\}");
      MatchCollection matches = replacements.Matches(input);
      foreach (Match match in matches)
      {
        input = input.Replace(match.Value, GetByName(match.Groups[1].Value));
      }
      return input;
    }


    public static string GetMediaType(MediaType mediaType)
    {
      switch (mediaType)
      {
        case MyAlarm.MediaType.File:
          return File;

        case MyAlarm.MediaType.PlayList:
          return Playlist;

        case MyAlarm.MediaType.Message:
          return Message;

        default:
          return String.Empty;
      }
    }

    public static string GetDayName(DayOfWeek dayOfWeek)
    {
      return _info.GetDayName(dayOfWeek);
    }
    public static string GetShortestDayName(DayOfWeek dayOfWeek)
    {
      return _info.GetShortestDayName(dayOfWeek);
    }

    #endregion

    #region Translations / Strings

    /// <summary>
    /// These will be loaded with the language files content
    /// if the selected lang file is not found, it will first try to load en(us).xml as a backup
    /// if that also fails it will use the hardcoded strings as a last resort.
    /// </summary>
    
      //SetProperty("#MyAlarm.Label.Name", GUILocalizeStrings.Get(853), forceLogging);

    //SetProperty("#MyAlarm.Label.Enabled", GUILocalizeStrings.Get(852), forceLogging);
    //SetProperty("#MyAlarm.Label.ActiveDays", GUILocalizeStrings.Get(854), forceLogging);
    //SetProperty("#MyAlarm.Label.Delete", GUILocalizeStrings.Get(618), forceLogging);
    //SetProperty("#MyAlarm.Label.Rename", GUILocalizeStrings.Get(118), forceLogging);
    //SetProperty("#MyAlarm.Label.Time", GUILocalizeStrings.Get(855), forceLogging);
    //SetProperty("#MyAlarm.Label.Date", GUILocalizeStrings.Get(636), forceLogging);
    //SetProperty("#MyAlarm.Label.FadeVolume", GUILocalizeStrings.Get(860), forceLogging);
    //SetProperty("#MyAlarm.Label.WakupMp", GUILocalizeStrings.Get(871), forceLogging);
    //SetProperty("#MyAlarm.Label.MediaType", GUILocalizeStrings.Get(864), forceLogging);
    //SetProperty("#MyAlarm.Label.Recurring", GUILocalizeStrings.Get(870), forceLogging);
    
    //SetProperty("#MyAlarm.Label.NoMediaFound", GUILocalizeStrings.Get(872), forceLogging);


    // A
    public static string Alarm = "Alarm";
    public static string AlarmDetails = "Alarm Details";
    public static string AlarmWasModified = "Alarm was modified.";
    public static string AlarmDate = "Alarm Date";
    public static string AlarmTime = "Alarm Time";
    public static string AlarmDisabled = "Alarm Off";
    public static string AlarmEnabled = "Alarm On";
    
    // C
    public static string CancelAlarm = "Cancel";

    // D
    public static string DeleteAlarm = "Delete";
    public static string DoYouWantToSaveIt = "Do you want to save it?";

    // E
    public static string EnabledOnTheseDays = "Enabled on these days";
    public static string Error = "Error";
    public static string EditAlarm = "Edit";
    public static string ErrorLoadingPlaylist = "Error loading playlist:\n{0}";
    public static string ErrorPlayingFile = "Error when trying to play:\n{0}";

    // F
    public static string FadeInVolume = "Fade-in Volume";
    public static string File = "File";
    public static string FileDoesNotExist = "File:\n{0}\ndoes not exist!";

    // G

    // H

    // I

    // J

    // K

    // L

    // M
    public static string MediaType = "Media Type";
    public static string Message = "Message";

    // N
    public static string NewAlarm = "New Alarm";
    public static string NoFilesFound = "No sound files were found in {0}.\n\nYou need to add files there,\nto use sound files for alarms.";
    public static string NoPlaylistsFound = "No playlists were found in {0}.\n\nYou need to add files there,\nto use playlists for alarms.";
    public static string NoSnooze = "Dismiss snooze";
    
    // O

    // P
    public static string Playlist = "Playlist";
    public static string PlaylistDoesNotExist = "Playlist:\n{0}\ndoes not exist!";
    public static string PlaylistIsInvalid = "Playlist:\n{0}\nis invalid!";

    // R
    public static string Recurring = "Recurring";
    public static string RenameAlarm = "Rename";

    // S
    public static string SnoozeForXMinutes = "Snooze for {0} minutes.";
    public static string SaveAlarm = "Save";
    public static string SnoozeActive = "Snooze active";

    // T

    // U

    // V

    // W
    public static string WakeupPC = "Wake up computer for this alarm";

    // Y

    #endregion

  }

}