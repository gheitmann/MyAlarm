#region Copyright (C) 2005-2009 Team MediaPortal

// Copyright (C) 2005-2009 Team MediaPortal
// http://www.team-mediaportal.com
// 
// This Program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2, or (at your option)
// any later version.
// 
// This Program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with GNU Make; see the file COPYING.  If not, write to
// the Free Software Foundation, 675 Mass Ave, Cambridge, MA 02139, USA.
// http://www.gnu.org/copyleft/gpl.html

#endregion

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml.Serialization;
using MediaPortal.Configuration;
using MediaPortal.Profile;
using MediaPortal.ServiceImplementations;

namespace MyAlarm
{
  public enum PlaybackEndedAction
  {
    PlayOnce,
    MinPlayTime,
    MinPlayCount,
    NewSnoozeTime
  }

  public enum PlaybackStoppedAction
  {
    DoNothing,
    NewSnoozeTime
  }

  public enum MediaPlaybackStarted
  {
    StopMedia,
    VolumeIncrease,
    VolumeMaximum,
    DoNothing
  }

  public static class Settings
  {
    public const string PLUGIN_NAME = "MyAlarm";
    private const string SETTINGS_SECTION = "alarm";

    private static readonly string _alarmsConfigFile = Config.GetFile(Config.Dir.Config, "Alarms.xml");

    #region Properties

    /// <summary>
    /// Gets the alarms sound path from the configuration file
    /// </summary>
    public static string SoundPath
    {
      get
      {
        if (String.IsNullOrEmpty(_soundPath) || !Directory.Exists(_soundPath))
          _soundPath = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);

        return _soundPath;
      }
      set
      {
        if (Directory.Exists(value))
          _soundPath = value;
      }
    }
    private static string _soundPath;

    /// <summary>
    /// Gets the playlist path from the configuration file
    /// </summary>
    public static string PlaylistPath { get; private set; }

    /// <summary>
    /// Gets supported extensions for playlist files from the configuration file
    /// </summary>
    public static List<string> PlaylistExtensions { get; private set; }


    /// <summary>
    /// Gets the configured setting - whether the alarm volume setting should be applied
    /// </summary>
    public static bool SetVolume { get; set; }

    /// <summary>
    /// Gets the configured alarm volume setting
    /// </summary>
    public static int VolumeLevel { get; set; }

    /// <summary>
    /// Gets / Sets the loaded alarms
    /// </summary>
    public static List<Alarm> Alarms { get; private set; }

    public static bool DisableScrobbling { get; set; }

    public static bool StopOnMaxPlayTime { get; set; }
    public static int MaxPlayTime { get; set; }

    public static bool StopPlaybackOnAlarmClose { get; set; }

    public static PlaybackEndedAction OnPlaybackEnded { get; set; }
    public static int MinPlayTime { get; set; }
    public static TimeSpan MinPlayTimeSpan
    {
      get { return new TimeSpan(0, MinPlayTime, 0); }
    }
    public static int MinPlayCount { get; set; }
    public static int SnoozeTimeOnEnd { get; set; }

    public static PlaybackStoppedAction OnPlaybackStopped { get; set; }
    public static int SnoozeTimeOnStop { get; set; }

    public static MediaPlaybackStarted OnPlaybackStarted { get; set; }

    /// <summary>
    /// If enabled more infos will be logged
    /// </summary>
    public static bool VerboseLogging { get; set; }

    #endregion

    #region Contructor

    static Settings()
    {
      Alarms = new List<Alarm>();
      PlaylistExtensions = new List<string>();
      VerboseLogging = false;
    }

    #endregion Contructor

    public static void Load(bool loadAlarmList)
    {
      Log.Info("{0}: Settings.Load()", PLUGIN_NAME);

      using (MediaPortal.Profile.Settings xmlReader = new MPSettings())
      {
        SoundPath = xmlReader.GetValueAsString(SETTINGS_SECTION, "alarmSoundsFolder", "");
        PlaylistPath = xmlReader.GetValueAsString("music", "playlists", "");
        PlaylistExtensions.Clear();
        PlaylistExtensions.Add(".m3u");
        PlaylistExtensions.Add(".pls");
        PlaylistExtensions.Add(".b4s");
        PlaylistExtensions.Add(".wpl");

        SetVolume = xmlReader.GetValueAsBool(SETTINGS_SECTION, "alarmAlarmVolEnable", false);
        VolumeLevel = xmlReader.GetValueAsInt(SETTINGS_SECTION, "alarmAlarmVol", 0);
        DisableScrobbling = xmlReader.GetValueAsBool(SETTINGS_SECTION, "DisableScrobbling", true);

        // max playback time
        StopOnMaxPlayTime = xmlReader.GetValueAsBool(SETTINGS_SECTION, "StopOnMaxPlayTime", true);
        MaxPlayTime = xmlReader.GetValueAsInt(SETTINGS_SECTION, "MaxPlayTime", 180);

        StopPlaybackOnAlarmClose = xmlReader.GetValueAsBool(SETTINGS_SECTION, "StopPlaybackOnAlarmClose", false);

        // playback ended
        OnPlaybackEnded = (PlaybackEndedAction)xmlReader.GetValueAsInt(SETTINGS_SECTION, "OnPlaybackEnded", (int)PlaybackEndedAction.NewSnoozeTime);

        MinPlayCount = xmlReader.GetValueAsInt(SETTINGS_SECTION, "MinPlayCount", 2);
        MinPlayTime = xmlReader.GetValueAsInt(SETTINGS_SECTION, "MinPlayTime", 1);
        SnoozeTimeOnEnd = xmlReader.GetValueAsInt(SETTINGS_SECTION, "SnoozeTimeOnEnd", 5);

        // playback stopped
        OnPlaybackStopped = (PlaybackStoppedAction)xmlReader.GetValueAsInt(SETTINGS_SECTION, "OnPlaybackStopped", (int)PlaybackStoppedAction.NewSnoozeTime);

        SnoozeTimeOnStop = xmlReader.GetValueAsInt(SETTINGS_SECTION, "SnoozeTimeOnStop", 5);

        // started while media is playing
        OnPlaybackStarted = (MediaPlaybackStarted)xmlReader.GetValueAsInt(SETTINGS_SECTION, "OnPlaybackStarted", (int)MediaPlaybackStarted.VolumeIncrease);

        VerboseLogging = xmlReader.GetValueAsBool(SETTINGS_SECTION, "VerboseLogging", false);
      }

      if (loadAlarmList)
        LoadAlarmList();

      WriteToLog();
    }

    public static void Save()
    {
      Log.Info("{0}: Settings.Save()", PLUGIN_NAME);

      using (MediaPortal.Profile.Settings xmlWriter = new MPSettings())
      {
        xmlWriter.SetValue(SETTINGS_SECTION, "alarmSoundsFolder", SoundPath);

        xmlWriter.SetValueAsBool(SETTINGS_SECTION, "alarmAlarmVolEnable", SetVolume);
        xmlWriter.SetValue(SETTINGS_SECTION, "alarmAlarmVol", VolumeLevel);
        xmlWriter.SetValueAsBool(SETTINGS_SECTION, "DisableScrobbling", DisableScrobbling);
        
        // max playback time
        xmlWriter.SetValueAsBool(SETTINGS_SECTION, "StopOnMaxPlayTime", StopOnMaxPlayTime);
        xmlWriter.SetValue(SETTINGS_SECTION, "MaxPlayTime", MaxPlayTime);

        xmlWriter.SetValueAsBool(SETTINGS_SECTION, "StopPlaybackOnAlarmClose", StopPlaybackOnAlarmClose);

        // playback ended
        xmlWriter.SetValue(SETTINGS_SECTION, "OnPlaybackEnded", (int)OnPlaybackEnded);

        xmlWriter.SetValue(SETTINGS_SECTION, "MinPlayCount", MinPlayCount);
        xmlWriter.SetValue(SETTINGS_SECTION, "MinPlayTime", MinPlayTime);
        xmlWriter.SetValue(SETTINGS_SECTION, "SnoozeTimeOnEnd", SnoozeTimeOnEnd);

        // playback stopped
        xmlWriter.SetValue(SETTINGS_SECTION, "OnPlaybackStopped", (int)OnPlaybackStopped);

        xmlWriter.SetValue(SETTINGS_SECTION, "SnoozeTimeOnStop", SnoozeTimeOnStop);

        // started while media is playing
        xmlWriter.SetValue(SETTINGS_SECTION, "OnPlaybackStarted", (int)OnPlaybackStarted);

        xmlWriter.SetValueAsBool(SETTINGS_SECTION, "VerboseLogging", VerboseLogging);
      }

      SaveAlarmList();
    }

    public static void LoadDummyList()
    {
      Alarms.Clear();
      Alarms.Add(new Alarm {Name = "TestAlarm", MediaType = MediaType.File});
    }

    /// <summary>
    /// Load existing list from xml file 
    /// </summary>
    public static void LoadAlarmList()
    {
      Alarms.Clear();
      if (!File.Exists(_alarmsConfigFile)) return;

      // Deserialization
      XmlSerializer s = new XmlSerializer(typeof (List<Alarm>));
      TextReader r = new StreamReader(_alarmsConfigFile);

      try
      {
        Alarms.AddRange((List<Alarm>) s.Deserialize(r));
      }
      catch (Exception ex)
      {
        Log.Error("Error loading alarm list");
        Log.Error(ex);
      }

      r.Close();
    }

    /// <summary>
    /// Saves a new list with found transponders
    /// </summary>
    public static void SaveAlarmList()
    {
      // Serialization
      XmlSerializer s = new XmlSerializer(typeof (List<Alarm>));
      TextWriter w = new StreamWriter(_alarmsConfigFile);
      s.Serialize(w, Alarms);
      w.Close();
    }

    public static void WriteToLog()
    {
      if (!VerboseLogging) return;

      // get all properties
      PropertyInfo[] propertyInfos = typeof(Settings).GetProperties();
      // write property names and values
      foreach (PropertyInfo propertyInfo in propertyInfos)
      {
        object value = propertyInfo.GetValue(null, null);

        if (value is IList)
        {
          Log.Debug("{0}: {1}", PLUGIN_NAME, propertyInfo.Name);
          if (!(value is List<Alarm>)) continue;

          List<Alarm> list = value as List<Alarm>;
          foreach (Alarm alarm in list)
          {
            PropertyInfo[] alarmInfos = typeof(Alarm).GetProperties();
            foreach (PropertyInfo prop in alarmInfos)
            {
              object propVal = prop.GetValue(alarm, null);
              if (propVal == null) continue;
              Log.Debug("{0}-{3}: {1}  =  {2}", PLUGIN_NAME, prop.Name, propVal.ToString(), alarm);
            }
          }
        }
        else
        {
          Log.Info("{0}: {1}  =  {2}", PLUGIN_NAME, propertyInfo.Name, value.ToString());
        }
      }
    }
  }
}