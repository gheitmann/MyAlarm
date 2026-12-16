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
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using MediaPortal.Player;
using MediaPortal.Util;

namespace MyAlarm
{
  public partial class SetupForm : Form
  {
    #region Constructor

    public SetupForm()
    {
      InitializeComponent();

      DateTimeFormatInfo info = DateTimeFormatInfo.GetInstance(CultureInfo.CurrentCulture);
      mondayCheckBox.Text = info.GetDayName(DayOfWeek.Monday);
      tuesdayCheckBox.Text = info.GetDayName(DayOfWeek.Tuesday);
      wednesdayCheckBox.Text = info.GetDayName(DayOfWeek.Wednesday);
      thursdayCheckBox.Text = info.GetDayName(DayOfWeek.Thursday);
      fridayCheckBox.Text = info.GetDayName(DayOfWeek.Friday);
      saturdayCheckBox.Text = info.GetDayName(DayOfWeek.Saturday);
      sundayCheckBox.Text = info.GetDayName(DayOfWeek.Sunday);

      LoadSettings();

      UpdateControls(this, new EventArgs());
    }

    #endregion

    #region Properties

    public PlaybackEndedAction OnPlaybackEnded
    {
      get
      {
        if (onEndOnceRadioButton.Checked)
          return PlaybackEndedAction.PlayOnce;
        if (onEndMinTimeRadioButton.Checked)
          return PlaybackEndedAction.MinPlayTime;
        if (onEndMinCountRadioButton.Checked)
          return PlaybackEndedAction.MinPlayCount;

        //if (onEndSetSnoozeRadioButton.Checked)
        return PlaybackEndedAction.NewSnoozeTime;
      }
      set
      {
        onEndOnceRadioButton.Checked = value == PlaybackEndedAction.PlayOnce;
        onEndMinTimeRadioButton.Checked = value == PlaybackEndedAction.MinPlayTime;
        onEndMinCountRadioButton.Checked = value == PlaybackEndedAction.MinPlayCount;
        onEndSetSnoozeRadioButton.Checked = value == PlaybackEndedAction.NewSnoozeTime;
      }
    }

    public PlaybackStoppedAction OnPlaybackStopped
    {
      get
      {
        if (onStopDoNothingRadioButton.Checked)
          return PlaybackStoppedAction.DoNothing;

        //if (onStopSetSnoozeRadioButton.Checked)
        return PlaybackStoppedAction.NewSnoozeTime;
      }
      set
      {
        onStopDoNothingRadioButton.Checked = value == PlaybackStoppedAction.DoNothing;
        onStopSetSnoozeRadioButton.Checked = value == PlaybackStoppedAction.NewSnoozeTime;
      }
    }

    public MediaPlaybackStarted OnPlayback
    {
      get
      {
        if (onPlayNothingRadioButton.Checked)
          return MediaPlaybackStarted.DoNothing;
        if (onPlayFadeVolRadioButton.Checked)
          return MediaPlaybackStarted.VolumeIncrease;
        if (onPlayMaxVolRadioButton.Checked)
          return MediaPlaybackStarted.VolumeMaximum;
        
        //if (onPlayStopRadioButton.Checked)
        return MediaPlaybackStarted.StopMedia;
      }
      set
      {
        onPlayNothingRadioButton.Checked = value == MediaPlaybackStarted.DoNothing;
        onPlayFadeVolRadioButton.Checked = value == MediaPlaybackStarted.VolumeIncrease;
        onPlayMaxVolRadioButton.Checked = value == MediaPlaybackStarted.VolumeMaximum;
        onPlayStopRadioButton.Checked = value == MediaPlaybackStarted.StopMedia;
      }
    }

    #endregion

    #region load / save Settings

    /// <summary>
    /// Loads my alarm settings from the profile xml.
    /// </summary>
    private void LoadSettings()
    {
      Settings.Load(true);

      soundsFolderTextBox.Text = Settings.SoundPath;

      chkEnableDefaultVol.Checked = Settings.SetVolume;
      //make sure the button states are correct
      chkEnableDefaultVol_CheckedChanged(this, new EventArgs());

      //convert real volume value to percentage first
      NUDAlarmVol.Value = ConvertRealVolumeToPercentage(Settings.VolumeLevel);

      // last fm
      disableScrobblingCheckBox.Checked = Settings.DisableScrobbling;

      // //ADVANCED SETTINGS
      // max playback time
      maxPlayTimeCheckBox.Checked = Settings.StopOnMaxPlayTime;
      maxPlayTimeNumericUpDown.Value = Settings.MaxPlayTime;

      stopPlaybackCheckBox.Checked = Settings.StopPlaybackOnAlarmClose;

      verboseLoggingcheckBox.Checked = Settings.VerboseLogging;

      // playback ended
      OnPlaybackEnded = Settings.OnPlaybackEnded;
      onEndMinTimeNumericUpDown.Value = Settings.MinPlayTime;
      onEndMinCountNumericUpDown.Value = Settings.MinPlayCount;
      onEndSetSnoozeNumericUpDown.Value = Settings.SnoozeTimeOnEnd;

      // playback stopped
      OnPlaybackStopped = Settings.OnPlaybackStopped;
      onStopSetSnoozeNumericUpDown.Value = Settings.SnoozeTimeOnStop;

      // started while media is playing
      OnPlayback = Settings.OnPlaybackStarted;

      //fill comboboxes
      mediaTypeComboBox.DataSource = Enum.GetValues(typeof(MediaType));
      //mediaTypeComboBox.Items.Clear();
      //foreach (object obj in Enum.GetValues(typeof (MediaType)))
      //  x.Items.AddRange(Enum.GetNames(typeof(T)))
      //  mediaTypeComboBox.Items.Add(obj);

      playlistsComboBox.Items.Clear();
      foreach (string ext in Settings.PlaylistExtensions)
        foreach (string file in Directory.GetFiles(Settings.PlaylistPath, "*" + ext))
          playlistsComboBox.Items.Add(Path.GetFileName(file));

      soundsComboBox.Items.Clear();
      foreach (string ext in Utils.AudioExtensions)
        foreach (string file in Directory.GetFiles(Settings.SoundPath, "*" + ext))
          soundsComboBox.Items.Add(Path.GetFileName(file));

      //set datasource
      alarmBindingSource.DataSource = new BindingList<Alarm>(Settings.Alarms);
    }

    /// <summary>
    /// Saves my alarm settings to the profile xml.
    /// </summary>
    private void SaveSettings()
    {
      Settings.SoundPath = soundsFolderTextBox.Text;
      Settings.DisableScrobbling = disableScrobblingCheckBox.Checked;

      // //ADVANCED SETTINGS
      // max playback time
      Settings.StopOnMaxPlayTime = maxPlayTimeCheckBox.Checked;
      Settings.MaxPlayTime = (int)maxPlayTimeNumericUpDown.Value;

      Settings.StopPlaybackOnAlarmClose = stopPlaybackCheckBox.Checked;

      Settings.VerboseLogging = verboseLoggingcheckBox.Checked;

      // playback ended
      Settings.OnPlaybackEnded = OnPlaybackEnded;
      Settings.MinPlayTime = (int) onEndMinTimeNumericUpDown.Value;
      Settings.MinPlayCount = (int) onEndMinCountNumericUpDown.Value;
      Settings.SnoozeTimeOnEnd = (int)onEndSetSnoozeNumericUpDown.Value;

      // playback stopped
      Settings.OnPlaybackStopped = OnPlaybackStopped;
      Settings.SnoozeTimeOnStop = (int)onStopSetSnoozeNumericUpDown.Value;

      // started while media is playing
      Settings.OnPlaybackStarted = OnPlayback;

      Settings.SetVolume = chkEnableDefaultVol.Checked;
      Settings.VolumeLevel = ConvertPercentageToRealVolume(NUDAlarmVol.Value);

      Settings.Save();
    }

    #endregion

    #region Windows Forms events

    private void okButton_Click(object sender, EventArgs e)
    {
      SaveSettings();
      Close();
    }

    private void cancelButton_Click(object sender, EventArgs e)
    {
      Close();
    }


    private void browseSoundFolderButton_Click(object sender, EventArgs e)
    {
      FolderBrowserDialog fd = new FolderBrowserDialog();
      fd.Description = "Select the folder where alarm sounds will be stored";
      fd.ShowNewFolderButton = true;
      fd.SelectedPath = soundsFolderTextBox.Text;

      if (fd.ShowDialog(this) == DialogResult.OK
          && soundsFolderTextBox.Text != fd.SelectedPath)
      {
        soundsFolderTextBox.Text = fd.SelectedPath;

        soundsComboBox.Items.Clear();
        foreach (string ext in Utils.AudioExtensions)
          foreach (string file in Directory.GetFiles(soundsFolderTextBox.Text, "*" + ext))
            soundsComboBox.Items.Add(Path.GetFileName(file));
      }
    }

    private void cmdAlarmVolTest_Click(object sender, EventArgs e)
    {
      VolumeHandler volumeHandler = VolumeHandler.Instance;

      //convert the volume percentage into real value
      int realVolume;
      realVolume = ConvertPercentageToRealVolume(NUDAlarmVol.Value);

      //save the current volume setting
      int existingVolume;
      existingVolume = volumeHandler.Volume;

      //set the test volume setting
      volumeHandler.Volume = realVolume;

      //play windows sound
      const string testAudioFilePath = @"C:\windows\Media\chimes.wav";
      if (File.Exists(testAudioFilePath))
      {
        Utils.PlaySound(testAudioFilePath, true, true);
      }
      else
      {
        MessageBox.Show("Cannot find the file " + testAudioFilePath + "." + Environment.NewLine + Environment.NewLine +
                        "Try using another program to play something now - the current volume setting is the alarm volume setting. Pressing OK now will revert the volume to the previous setting.");
      }

      //revert the volume setting to the previous one
      volumeHandler.Volume = existingVolume;
    }

    private void chkEnableDefaultVol_CheckedChanged(object sender, EventArgs e)
    {
      NUDAlarmVol.Enabled = chkEnableDefaultVol.Checked;
      cmdAlarmVolTest.Enabled = chkEnableDefaultVol.Checked;
    }


    private void newAlarmButton_Click(object sender, EventArgs e)
    {
      alarmBindingSource.AddNew();
    }

    private void removeAlarmButton_Click(object sender, EventArgs e)
    {
      alarmBindingSource.RemoveCurrent();
    }

    private void recurringCheckBox_CheckedChanged(object sender, EventArgs e)
    {
      groupBoxRecurring.Enabled = recurringCheckBox.Checked;
      groupBoxOnce.Enabled = !recurringCheckBox.Checked;
    }

    private void mediaTypeComboBox_SelectedValueChanged(object sender, EventArgs e)
    {
      switch ((MediaType) mediaTypeComboBox.SelectedItem)
      {
        case MediaType.File:
          groupBoxSound.Enabled = true;
          groupBoxPlaylist.Enabled = false;
          groupBoxMessage.Enabled = false;
          break;

        case MediaType.PlayList:
          groupBoxSound.Enabled = false;
          groupBoxPlaylist.Enabled = true;
          groupBoxMessage.Enabled = false;
          break;

        case MediaType.Message:
          groupBoxSound.Enabled = false;
          groupBoxPlaylist.Enabled = false;
          groupBoxMessage.Enabled = true;
          break;
      }
    }

    #endregion

    /// <summary>
    /// Converts the real volume value into a volume percentage
    /// </summary>
    /// <param name="realVolume">real volume value</param>
    /// <returns></returns>
    private static int ConvertRealVolumeToPercentage(decimal realVolume)
    {
      decimal tmpVolume;
      VolumeHandler volumeHandler = VolumeHandler.Instance;
      tmpVolume = realVolume;
      tmpVolume = tmpVolume / (volumeHandler.Maximum - volumeHandler.Minimum);
      tmpVolume = tmpVolume * 100;
      return (int) Math.Round(tmpVolume, 0);
    }

    /// <summary>
    /// Converts the volume percentage into a real volume value
    /// </summary>
    /// <param name="percentVolume">volume percentage value, e.g. 50</param>
    /// <returns></returns>
    private static int ConvertPercentageToRealVolume(decimal percentVolume)
    {
      VolumeHandler volumeHandler = VolumeHandler.Instance;

      decimal tmpVolume;
      tmpVolume = percentVolume;
      tmpVolume = tmpVolume / 100;
      tmpVolume = tmpVolume * (volumeHandler.Maximum - volumeHandler.Minimum);
      tmpVolume = tmpVolume + volumeHandler.Minimum;

      return (int) Math.Round(tmpVolume, 0);
    }

    private void button1_Click_1(object sender, EventArgs e)
    {
      DirectoryInfo playlistInfo = new DirectoryInfo(Settings.PlaylistPath);
      DirectoryInfo soundInfo = new DirectoryInfo(Settings.SoundPath);
      textBox3.Text = Settings.PlaylistPath + Environment.NewLine +
                      playlistInfo.GetFiles().Length + Environment.NewLine +
                      Settings.SoundPath + Environment.NewLine +
                      soundInfo.GetFiles().Length;
    }

    private void UpdateControls(object sender, EventArgs e)
    {
      onEndMinCountNumericUpDown.Enabled = onEndMinCountRadioButton.Checked;
      onEndMinTimeNumericUpDown.Enabled = onEndMinTimeRadioButton.Checked;
      onEndSetSnoozeNumericUpDown.Enabled = onEndSetSnoozeRadioButton.Checked;

      onStopSetSnoozeNumericUpDown.Enabled = onStopSetSnoozeRadioButton.Checked;

      maxPlayTimeNumericUpDown.Enabled = maxPlayTimeCheckBox.Checked;
    }
  }
}