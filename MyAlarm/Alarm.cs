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
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;
using MediaPortal.Dialogs;
using MediaPortal.GUI.Library;
using MediaPortal.Player;
using MediaPortal.Playlists;
using Action = MediaPortal.GUI.Library.Action;
using Log=MediaPortal.ServiceImplementations.Log;

namespace MyAlarm
{
  public enum MediaType
  {
    PlayList,
    File,
    Message,
  }

  [XmlRoot]
  public class Alarm : IDisposable, IEquatable<Alarm>
  {
    #region Private Variables

    private static readonly Timer _stopAlarmTimer = new Timer();
    private readonly Timer _alarmTimer = new Timer();
    private readonly Timer _volumeFadeTimer = new Timer();

    private static DateTime _stopAlarmTime = DateTime.MinValue; //ensure that its before the current time
    private DateTime _snoozeAlarmTime = DateTime.MinValue; //special date indicating snooze is off
    
    private bool _enabled;
    private DateTime _time;
    private int _previousVolumeFadeLevel;
    private bool _playbackWasAllowed;
    private PlayListPlayer _playlistPlayer;
    private BackgroundWorker _backgroundWorker;

    // constants
    private const int MAX_ALARMS = 20;

    #endregion

    #region Constructor

    static Alarm()
    {
      _stopAlarmTimer.Tick += OnStopAlarmTimer;
      _stopAlarmTimer.Interval = 10 * 1000;
    }

    public Alarm()
    {
      Time = DateTime.Now;
      ID = Guid.NewGuid();

      LastTriggeredTime = DateTime.MinValue;
      MediaType = MediaType.File;
      Sound = String.Empty;
      Playlist = String.Empty;

      _playlistPlayer = PlayListPlayer.SingletonPlayer;

      _playbackWasAllowed = false;

      // init timers
      _alarmTimer.Tick += OnAlarmTimer;
      _alarmTimer.Interval = 10 * 1000;
      _volumeFadeTimer.Tick += OnVolumeFadeTimer;
      _volumeFadeTimer.Interval = 600;
    }

    #endregion

    #region Public Properties

    public bool Enabled
    {
      get { return _enabled; }
      set
      {
        _enabled = value;
        _alarmTimer.Enabled = value && IsMediaPortal();
        if (!value)
        {
          _stopAlarmTimer.Enabled = false;
          // reset snooze timer, if set
          _snoozeAlarmTime = DateTime.MinValue;
        }
      }
    }
    public string Name { get; set; }

    public DateTime SnoozeAlarmTime 
    {
      get { return _snoozeAlarmTime; }
      set
      {
        _snoozeAlarmTime = value;

        GUIMessage msg = new GUIMessage(GUIMessage.MessageType.GUI_MSG_USER, GUIAlarm.WINDOW_ALARM, GUIAlarm.WINDOW_ALARM, 0, 1, 0, null);
        GUIGraphicsContext.SendMessage(msg);
      }
    }

    public DateTime Time 
    {
      get { return _time; }
      set
      {
        if (_time != value)
          SnoozeAlarmTime = DateTime.MinValue;

        _time = value;
      }
    }
    
    public bool Recurring { get; set; }
    public bool Mon { get; set; }
    public bool Tue { get; set; }
    public bool Wed { get; set; }
    public bool Thu { get; set; }
    public bool Fri { get; set; }
    public bool Sat { get; set; }
    public bool Sun { get; set; }

    public bool Wakeup { get; set; }
    public bool VolumeFade { get; set; }

    public MediaType MediaType { get; set; }
    public string Sound { get; set; }
    public string Playlist { get; set; }
    public string Message { get; set; }

    [XmlIgnore]
    public Guid ID { get; private set; }

    [XmlIgnore]
    public DateTime LastTriggeredTime { get; set; }

    /// <summary>
    /// Gets the next time, the alarm is triggered initially, excluding snooze time.
    /// </summary>
    [XmlIgnore]
    public DateTime NextAlarmInitTime
    {
      get
      {
        // only return the datetime property if alarm is NON-recurring
        if (!Recurring)
          return Time;

        // resolve recurring alarm to next trigger date
        // loop through the next 7 days to
        // find the next enabled day for the alarm
        for (int i = 0; i < 8; i++)
        {
          // check if alarm is enabled for this weekday, otherwise try next day
          DateTime dayToCheck = DateTime.Now.AddDays(i);
          if (!IsDayEnabled(dayToCheck.DayOfWeek)) continue;

          // alarm is enabled for this DayOfWeek, combine date found with alarm trigger time
          dayToCheck = new DateTime(dayToCheck.Year, dayToCheck.Month, dayToCheck.Day,
                                    Time.Hour, Time.Minute, Time.Second);

          // check to see if the alarm for this day has passed or not
          // extra 15 seconds leeway for OnTimer to act before the next alarm trigger time is reported
          // ensure the leeway time is MORE THAN the alarm timer interval, otherwise intermittent alarm
          // not triggering issues will arise
          if (DateTime.Compare(dayToCheck.AddSeconds(15), DateTime.Now) >= 0)
            return dayToCheck;
        }

        // it's a recurring alarm, but no day was enabled by user, return minValue
        return DateTime.MinValue;
      }
    }

    /// <summary>
    /// Gets the next time, the alarm is triggered, including snooze time.
    /// </summary>
    [XmlIgnore]
    public DateTime NextAlarmTriggerTime
    {
      get
      {
        DateTime tmpNextAlarmTriggerTime = NextAlarmInitTime;

        // if snooze is disabled (DateTime(1901,1,1)) then return next alarm trigger time 
        if (_snoozeAlarmTime == DateTime.MinValue)
          return tmpNextAlarmTriggerTime;

        // check to see if snooze time is still valid, if not, reset it and return the next alarm trigger time
        // 1 minute is added to the _snoozeAlarmTime for comparison to give leeway for the snooze alarm to trigger
        if ((DateTime.Compare(_snoozeAlarmTime.AddMinutes(1), DateTime.Now) < 0) || (DateTime.Now < tmpNextAlarmTriggerTime && tmpNextAlarmTriggerTime < _snoozeAlarmTime))
        {
          SnoozeAlarmTime = DateTime.MinValue;
          return tmpNextAlarmTriggerTime;
        }

        return _snoozeAlarmTime;
      }
    }

    /// <summary>
    /// Gets/sets the stopalarmtime
    /// </summary>
    [XmlIgnore]
    public static DateTime StopAlarmTime
    {
      get { return _stopAlarmTime; }
      set
      {
        // only take the later datetime value
        if (DateTime.Compare(value, _stopAlarmTime) > 0)
        {
          _stopAlarmTime = value;
          _stopAlarmTimer.Enabled = true;
        }
        // if value is before current time, assume StopAlarmTimer is to be disabled
        else if (DateTime.Compare(value, DateTime.Now) < 0)
        {
          _stopAlarmTime = value;
          _stopAlarmTimer.Enabled = false;
        }
      }
    }

    #region Playback properties

    [XmlIgnore]
    public int PlayCount { get; private set; }

    [XmlIgnore]
    public TimeSpan PlayTime
    {
      get { return DateTime.Now.Subtract(LastTriggeredTime); }
    }

    [XmlIgnore]
    public bool Playing { get; private set; }

    #endregion

    private bool AlarmTriggerDialogOpen
    {
      get
      {
        if (_backgroundWorker == null)
          return false;
        
        return _backgroundWorker.IsBusy;
      }
    }

    #endregion

    #region Timer handler

    private void OnAlarmTimer(object sender, EventArgs e)
    {
      // check if this instance of the alarm has been triggered for this minute
      if (DateTime.Now.Subtract(LastTriggeredTime).TotalMinutes <= 1) return;

      // check if the NextAlarmTriggerTime is before the current time,
      // once-off alarm was missed - disable alarm
      if (DateTime.Now.Subtract(NextAlarmTriggerTime).TotalMinutes > 1)
      {
        // if dialog is still open do nothing, wait until closed
        if ((_backgroundWorker != null) && (_backgroundWorker.IsBusy))
          return;

        Log.Info("MyAlarm '{0}' could not fire at {1}. Computer not on and wake up not allowed?",
                 Name,
                 NextAlarmTriggerTime.ToString());

        // disable alarm timer, because it is a non-recurring alarm
        Enabled = false;
        Save();
        GUIMessage msg = new GUIMessage(GUIMessage.MessageType.GUI_MSG_USER, GUIAlarm.WINDOW_ALARM, GUIAlarm.WINDOW_ALARM, 0, 1, 0, this);
        GUIGraphicsContext.SendMessage(msg);
        return;
      }

      // return if alarm is NOT within the current minute
      if ((DateTime.Compare(NextAlarmTriggerTime, DateTime.Now) > 0) ||
          (DateTime.Compare(NextAlarmTriggerTime, DateTime.Now.AddMinutes(-1)) < 0))
        return;

      // now trigger the alarm
      Log.Info("MyAlarm: {0} fired at {1}", Name, DateTime.Now);

      LastTriggeredTime = DateTime.Now;

      // reset snooze timer, if set
      _snoozeAlarmTime = DateTime.MinValue;

      switch (MediaType)
      {
        case MediaType.File:
          InitPlayFile();
          break;

        case MediaType.PlayList:
          InitStartPlaylist();
          break;

        case MediaType.Message:
          //ShowMessage();
          break;
      }

      PrepareAlarmTriggeredDialog();

      if (Settings.StopOnMaxPlayTime)
        StopAlarmTime = DateTime.Now.AddMinutes(Settings.MaxPlayTime);
    }

    private void OnVolumeFadeTimer(Object sender, EventArgs e)
    {
      // check if volume has been changed by user
      // check if volume is already maximum
      if (_previousVolumeFadeLevel == VolumeHandler.Instance.Volume
        && VolumeHandler.Instance.Volume != VolumeHandler.Instance.Maximum)
        SetVolume(VolumeHandler.Instance.Next);
      else
      {
        _volumeFadeTimer.Enabled = false;

        if (_previousVolumeFadeLevel != VolumeHandler.Instance.Volume)
          GUIAlarm.LogVerbose("VolumeFadeTimer stopped: user changed volume manually");
        else if (VolumeHandler.Instance.Volume == VolumeHandler.Instance.Maximum)
          GUIAlarm.LogVerbose("VolumeFadeTimer stopped: reached maximum volume level");
      }
    }

    /// <summary>
    /// Reacts to the StopAlarmTimer - if the time has passed, stop the alarm.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private static void OnStopAlarmTimer(Object sender, EventArgs e)
    {
      if (DateTime.Compare(_stopAlarmTime, DateTime.Now) > 0) return;

      int alarmTriggerDialogsOpen = Settings.Alarms.Count(a => a.AlarmTriggerDialogOpen);

      // only stop player if dialog is open
      if (alarmTriggerDialogsOpen > 0)
      {
        //dismiss all alarm trigger dialogs
        for (int i = 0; i < alarmTriggerDialogsOpen; i++)
        {
          Action act = new Action
                         {
                           wID = Action.ActionType.REMOTE_6
                         };

          GUIGraphicsContext.OnAction(act);
        }

        // stop player
        g_Player.Stop();
      }

      _stopAlarmTimer.Enabled = false;

      //NOTE: to disable the StopAlarmTimer, set Alarm.StopAlarmTime = new DateTime(1901,1,1);
    }

    #endregion

    #region Alarm Triggered Dialog

    private void PrepareAlarmTriggeredDialog()
    { 
      // load alarm dialog in different thread - allows PowerScheduler to continue working
      // properly (as it requires the UI thread, and dialogs steal the UI thread when modal)
      _backgroundWorker = new BackgroundWorker();
      _backgroundWorker.DoWork += ShowAlarmTriggeredDialog_DoWork;
      _backgroundWorker.RunWorkerCompleted +=
        ShowAlarmTriggeredDialog_RunWorkerCompleted;

      // build dialog title
      string dialogTitle;
      if (MediaType == MediaType.Message || !String.IsNullOrEmpty(Message))
        dialogTitle = Message;
      else
        dialogTitle = Translation.Alarm + ": " + Name;

      // run thread
      _backgroundWorker.RunWorkerAsync(dialogTitle);
    }

    /// <summary>
    /// Method that shows the alarm triggered dialog - to dismiss or snooze alarm
    /// </summary>
    public void ShowAlarmTriggeredDialog_DoWork(object sender, DoWorkEventArgs e)
    {
      if (GUIWindowManager.IsRouted) // Don't show two dialogs at the same time
      {
        e.Result = 1; // try it once again in 1 minute
        return;
      }

      GUIDialogMenu dlgAlarmOpts = (GUIDialogMenu) GUIWindowManager.GetWindow((int) GUIWindow.Window.WINDOW_DIALOG_MENU);
      dlgAlarmOpts.Reset();

      dlgAlarmOpts.SetHeading((string) e.Argument);

      dlgAlarmOpts.Add(String.Format(Translation.SnoozeForXMinutes, 5));
      dlgAlarmOpts.Add(String.Format(Translation.SnoozeForXMinutes, 10));
      dlgAlarmOpts.Add(String.Format(Translation.SnoozeForXMinutes, 15));
      dlgAlarmOpts.Add(String.Format(Translation.SnoozeForXMinutes, 30));
      dlgAlarmOpts.Add(String.Format(Translation.SnoozeForXMinutes, 60));
      dlgAlarmOpts.Add(Translation.NoSnooze);

      dlgAlarmOpts.DoModal(GUIWindowManager.ActiveWindow);

      // process dialog result
      switch (dlgAlarmOpts.SelectedLabel)
      {
        case 0:
          e.Result = 5;
          break;

        case 1:
          e.Result = 10;
          break;

        case 2:
          e.Result = 15;
          break;

        case 3:
          e.Result = 30;
          break;

        case 4:
          e.Result = 60;
          break;

        default:
          e.Result = 0;
          break;
      }
    }

    /// <summary>
    /// Event handler for when the AlarmTriggeredDialog thread is finished
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void ShowAlarmTriggeredDialog_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
    {
      SetSnoozePeriod((int)e.Result);
      if ((int)e.Result <= 0)
      {
        GUIAlarm.LogVerbose("ShowAlarmTriggeredDialog_RunWorkerCompleted(): no snooze was set, alarm was fired, NextAlarmTriggerTime is " + NextAlarmTriggerTime);
        if (DateTime.Now.Subtract(NextAlarmTriggerTime).TotalMinutes > 0)
        {
          GUIAlarm.LogVerbose("ShowAlarmTriggeredDialog_RunWorkerCompleted(): no snooze was set, alarm was fired and can be disabled");
          Enabled = false;
          Save();
          GUIMessage msg = new GUIMessage(GUIMessage.MessageType.GUI_MSG_USER, GUIAlarm.WINDOW_ALARM, GUIAlarm.WINDOW_ALARM, 0, 1, 0, this);
          GUIGraphicsContext.SendMessage(msg);
        }
      }
      _backgroundWorker.Dispose();
    }

    /// <summary>
    /// Sets the snooze period and disallowShutdown
    /// </summary>
    /// <param name="minutes"></param>
    private void SetSnoozePeriod(int minutes)
    {
      DeInitPlayback();

      if (minutes <= 0)
      {
        if (Settings.StopPlaybackOnAlarmClose && _playbackWasAllowed && MediaType != MediaType.Message)
          g_Player.Stop();
        return;
      }

      // if snooze, stop media playback
      if (_playbackWasAllowed && MediaType != MediaType.Message)
        g_Player.Stop();

      // set snooze time
      SnoozeAlarmTime = DateTime.Now.AddMinutes(minutes);

      GUIAlarm.LogVerbose("SetSnoozePeriod: snooze, next alarm trigger {0}", NextAlarmTriggerTime);
    }

    private void CloseAlarmTriggeredDialog()
    {
      if (AlarmTriggerDialogOpen)
      {
        Action act = new Action
                       {
                         wID = Action.ActionType.ACTION_PREVIOUS_MENU
                       };

        GUIGraphicsContext.OnAction(act);
        
        GUIAlarm.LogVerbose("Alarm.CloseAlarmTriggeredDialog(): dialog window closed");
      }
    }

    #endregion

    #region General Media handling
    
    private bool AllowAlarmMediaPlayback()
    {
      if (!g_Player.Playing) return true;

      switch (Settings.OnPlaybackStarted)
      {
        case MediaPlaybackStarted.DoNothing:
          break;

        case MediaPlaybackStarted.VolumeIncrease:
          SetVolume(VolumeHandler.Instance.Volume);
          _volumeFadeTimer.Enabled = true;
          break;

        case MediaPlaybackStarted.VolumeMaximum:
          SetVolume(VolumeHandler.Instance.Maximum);
          break;

        case MediaPlaybackStarted.StopMedia:
          g_Player.Stop();
          return true;
      }

      return false;
    }

    private void PlayMedia()
    {
      switch (MediaType)
      {
        case MediaType.File:
          PlayFile();
          break;

        case MediaType.PlayList:
          StartPlaylist();
          break;
      }
    }

    private void InitMedia()
    {
      // check if other media is playing
      _playbackWasAllowed = AllowAlarmMediaPlayback();
      if (!_playbackWasAllowed)
        return;

      // init playback
      g_Player.PlayBackEnded += g_Player_PlayBackEnded;
      g_Player.PlayBackStopped += g_Player_PlayBackStopped;

      // stop audioscrobbler
      StopAudioScrobbler();
      // init volume
      InitVolume();
      // init playcount
      PlayCount = 0;

      switch (MediaType)
      {
        case MediaType.File:
          PlayFile();
          break;

        case MediaType.PlayList:
          StartPlaylist();
          break;
      }
    }

    private void DeInitPlayback()
    {
      try
      { g_Player.PlayBackEnded -= g_Player_PlayBackEnded; }
      catch { }
      try
      { g_Player.PlayBackStopped -= g_Player_PlayBackStopped; }
      catch { }

      StartAudioScrobbler();
    }


    void g_Player_PlayBackStopped(g_Player.MediaType type, int stoptime, string filename)
    {
      if (AlarmTriggerDialogOpen)
      {
        CloseAlarmTriggeredDialog();

        switch (Settings.OnPlaybackStopped)
        {
          case PlaybackStoppedAction.DoNothing:
            GUIAlarm.LogVerbose("g_Player_PlayBackStopped(): no snooze will be set");
            break;

          case PlaybackStoppedAction.NewSnoozeTime:
            if (Settings.SnoozeTimeOnStop > 0)
            {
              GUIAlarm.LogVerbose("g_Player_PlayBackStopped(): setting new snooze time to " + Settings.SnoozeTimeOnStop + " minutes");
              SetSnoozePeriod(Settings.SnoozeTimeOnStop);
              Enabled = true;
              Save();
              GUIMessage msg = new GUIMessage(GUIMessage.MessageType.GUI_MSG_USER, GUIAlarm.WINDOW_ALARM, GUIAlarm.WINDOW_ALARM, 0, 1, 0, this);
              GUIGraphicsContext.SendMessage(msg);
            }
            break;
        }
      }
      
      DeInitPlayback();
    }

    /// <summary>
    /// Handles the playback ended event to loop the sound file if necessary
    /// </summary>
    /// <param name="type"></param>
    /// <param name="filename"></param>
    private void g_Player_PlayBackEnded(g_Player.MediaType type, string filename)
    {
      // track ended
      // check if complete playlist ended or only a playlistitem ended
      switch (MediaType)
      {
        case MediaType.File:
          GUIAlarm.LogVerbose("g_Player_PlayBackEnded: MediaType.File");
          break;

        case MediaType.PlayList:
          GUIAlarm.LogVerbose("g_Player_PlayBackEnded: MediaType.PlayList > WARNING Playlist repeat not fully implemented yet");
          if (g_Player.Playing)
          {
            GUIAlarm.LogVerbose("g_Player_PlayBackEnded: gplayer playing, could mean playlist is continued");
            return;
          }

          GUIAlarm.LogVerbose("g_Player_PlayBackEnded: gplayer NOT playing, could mean playlist is finished");
          break;

        case MediaType.Message:
          GUIAlarm.LogVerbose("g_Player_PlayBackEnded: other MediaType > ERROR This shouldn't be called in this case");
          return;
      }

      switch (Settings.OnPlaybackEnded)
      {
        case PlaybackEndedAction.PlayOnce:
          GUIAlarm.LogVerbose("g_Player_PlayBackEnded: PlaybackEndedAction.PlayOnce");
          break;

        case PlaybackEndedAction.MinPlayCount:
          if (PlayCount < Settings.MinPlayCount)
          {
            PlayMedia();
            return;
          }
          GUIAlarm.LogVerbose("g_Player_PlayBackEnded: current PlayCount '{0}' reached minimum '{1}'",
                              PlayCount, Settings.MinPlayCount);
          break;

        case PlaybackEndedAction.MinPlayTime:
          if (PlayTime < Settings.MinPlayTimeSpan)
          {
            PlayMedia();
            return;
          }
          GUIAlarm.LogVerbose("g_Player_PlayBackEnded: current PlayTime '{0}' reached minimum '{1}' minutes",
                              PlayCount, Settings.MinPlayTime);
          break;

        case PlaybackEndedAction.NewSnoozeTime:
          SetSnoozePeriod(Settings.SnoozeTimeOnStop);
          return;
      }

      CloseAlarmTriggeredDialog();
      DeInitPlayback();
    }


    private static IPlugin _audioscrobblerPlugin;
    private static bool _asDisabledByAlarm;
    private static void StartAudioScrobbler()
    {
      if (!Settings.DisableScrobbling) return;
      if (!_asDisabledByAlarm) return;

      _asDisabledByAlarm = false;
      Log.Info("MyAlarm: Starting Audioscrobbler after Alarm is finished");
      _audioscrobblerPlugin.Start();
    }

    private static void StopAudioScrobbler()
    {
      if (!Settings.DisableScrobbling) return;
      if (!PluginManager.IsPluginNameEnabled2("Audioscrobbler"))
      {
        GUIAlarm.LogVerbose("StopAudioScrobbler: Audioscrobbler plugin is disabled");
        return;
      }

      if (_audioscrobblerPlugin == null)
      {
        GUIAlarm.LogVerbose("MyAlarm: Searching Audioscrobbler in plugin manager");
        foreach (IPlugin plugin in PluginManager.NonGUIPlugins)
        {
          if (plugin.ToString() != "MediaPortal.Audioscrobbler.AudioscrobblerPlugin") continue;

          _audioscrobblerPlugin = plugin;

          break;
        }
      }

      if (_audioscrobblerPlugin == null)
      {
        Log.Info("MyAlarm: Audioscrobbler not found in plugin manager");
      }
      else
      {
        Log.Info("MyAlarm: Disabling Audioscrobbler during Alarm");
        _audioscrobblerPlugin.Stop();
        _asDisabledByAlarm = true;
      }
    }

    #endregion

    #region Media type handling

    private void InitPlayFile()
    {
      string filePath = Path.Combine(Settings.SoundPath, Sound);
      if (!File.Exists(filePath))
      {
        GUIAlarm.ShowDialog(Translation.Error, String.Format(Translation.FileDoesNotExist, filePath)); // 257 = Error
        return;
      }

      InitMedia();
    }

    private void PlayFile()
    {
      // increase play count, based on 0
      PlayCount++;
      GUIAlarm.LogVerbose("PlayFile: PlayCount {0}", PlayCount);
      GUIAlarm.LogVerbose("PlayFile: PlayTime {0} min", PlayTime);

      string filePath = Path.Combine(Settings.SoundPath, Sound);
      try
      {
        g_Player.Play(filePath);
      }
      catch (COMException)
      {
        GUIAlarm.ShowDialog(Translation.Error, String.Format(Translation.ErrorPlayingFile, filePath));
      }
    }


    private PlayList _playList;
    private void InitStartPlaylist()
    {
      string filePath = Path.Combine(Settings.PlaylistPath, Playlist);
      if (!File.Exists(filePath))
      {
        GUIAlarm.ShowDialog(Translation.Error, String.Format(Translation.PlaylistDoesNotExist, filePath));
        return;
      }
      if (!PlayListFactory.IsPlayList(filePath))
      {
        GUIAlarm.ShowDialog(Translation.Error, String.Format(Translation.PlaylistIsInvalid, filePath));
        return;
      }

      try
      {
        IPlayListIO loader = PlayListFactory.CreateIO(filePath);
        PlayList _playList = new PlayList();
        if (!loader.Load(_playList, filePath))
        {
          GUIAlarm.ShowDialog(Translation.Error, String.Format(Translation.ErrorLoadingPlaylist, filePath));
          return;
        }

        InitMedia();
      }
      catch (Exception ex)
      {
        Log.Error(ex);
      }
    }

    private void StartPlaylist()
    {
      // increase play count, based on 0
      PlayCount++;
      GUIAlarm.LogVerbose("PlayFile: PlayCount {0}", PlayCount);
      GUIAlarm.LogVerbose("PlayFile: PlayTime {0} min", PlayTime);

      try
      {
        if (_playList.Count == 1)
        {
          g_Player.Play(_playList[0].FileName);
          return;
        }

        _playlistPlayer.GetPlaylist(PlayListType.PLAYLIST_MUSIC_TEMP).Clear();
        foreach (PlayListItem playListItem in _playList)
          _playlistPlayer.GetPlaylist(PlayListType.PLAYLIST_MUSIC_TEMP).Add(playListItem);

        if (_playlistPlayer.GetPlaylist(PlayListType.PLAYLIST_MUSIC_TEMP).Count > 0)
        {
          _playlistPlayer.CurrentPlaylistType = PlayListType.PLAYLIST_MUSIC_TEMP;
          _playlistPlayer.Reset();
          _playlistPlayer.Play(0);
        }
      }
      catch (Exception ex)
      {
        Log.Error(ex);
      }
    }

    #endregion

    #region helper methods

    /// <summary>
    /// Checks if the current dayofweek for the alarm is enabled
    /// </summary>
    /// <returns>true if current dayofweek is enabled</returns>
    private bool IsDayEnabled()
    {
      switch (DateTime.Now.DayOfWeek)
      {
        case DayOfWeek.Monday:
          return Mon;
        case DayOfWeek.Tuesday:
          return Tue;
        case DayOfWeek.Wednesday:
          return Wed;
        case DayOfWeek.Thursday:
          return Thu;
        case DayOfWeek.Friday:
          return Fri;
        case DayOfWeek.Saturday:
          return Sat;
        case DayOfWeek.Sunday:
          return Sun;
      }
      return false;
    }

    /// <summary>
    /// Returns if the day parameter is enabled for this alarm
    /// </summary>
    /// <param name="day">day to check</param>
    /// <returns>True if day passed in is enabled</returns>
    private bool IsDayEnabled(DayOfWeek day)
    {
      switch (day)
      {
        case DayOfWeek.Monday:
          return Mon;
        case DayOfWeek.Tuesday:
          return Tue;
        case DayOfWeek.Wednesday:
          return Wed;
        case DayOfWeek.Thursday:
          return Thu;
        case DayOfWeek.Friday:
          return Fri;
        case DayOfWeek.Saturday:
          return Sat;
        case DayOfWeek.Sunday:
          return Sun;
      }

      return false;
    }

    /// <summary>
    /// Initialize volume level.
    /// if fading to min, else to max.
    /// </summary>
    private void InitVolume()
    {
      // enable fade timer if selected
      if (VolumeFade)
      {
        SetVolume(VolumeHandler.Instance.Minimum);
        _volumeFadeTimer.Enabled = true;
      }
      else
        SetVolume(VolumeHandler.Instance.Maximum);
    }

    private void SetVolume(int volume)
    {
      _previousVolumeFadeLevel = volume;
      VolumeHandler.Instance.Volume = volume;
    }

    private static bool IsMediaPortal()
    {
      return Path.GetFileName(Application.ExecutablePath).Equals(
        "MediaPortal.exe", StringComparison.InvariantCultureIgnoreCase);
    }

    #endregion

    #region AlarmList handling

    public static Alarm GetAlarmByID(Guid id)
    {
      return Settings.Alarms.Where(a => a.ID == id).FirstOrDefault();
    }

    public void Delete()
    {
      if (Settings.Alarms.Contains(this))
      {
        Settings.Alarms.Remove(this);
      }

      Settings.SaveAlarmList();
    }

    public void Save()
    {
      if (Settings.Alarms.Contains(this))
      {
        Settings.Alarms[Settings.Alarms.IndexOf(this)] = this;
      }
      else
      {
        Settings.Alarms.Add(this);
      }

      Settings.SaveAlarmList();
    }

    #endregion

    #region Overrides

    public override string ToString()
    {
      return Name;
    }

    #endregion

    #region IDisposable Members

    public void Dispose()
    {
      DeInitPlayback();
      _alarmTimer.Enabled = false;
      _alarmTimer.Dispose();
      _volumeFadeTimer.Enabled = false;
      _volumeFadeTimer.Dispose();
      _stopAlarmTimer.Enabled = false;
      _stopAlarmTimer.Dispose();
    }

    #endregion

    #region IEquatable<Alarm> Member

    public bool Equals(Alarm other)
    {
      if (ReferenceEquals(null, other)) return false;
      if (ReferenceEquals(this, other)) return true;
      return other.ID.Equals(ID);
    }

    public override int GetHashCode()
    {
      return ID.GetHashCode();
    }

    #endregion
  }
}