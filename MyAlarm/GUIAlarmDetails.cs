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
using System.Collections.Generic;
using System.Linq;
using MediaPortal.Dialogs;
using MediaPortal.GUI.Library;
using MediaPortal.Util;
using Action=MediaPortal.GUI.Library.Action;

namespace MyAlarm
{
  /// <summary>
  /// Windows for configuring alarm details.
  /// </summary>
  public class GUIAlarmDetails : GUIWindow, IDisposable
  {
    internal const int WINDOW_ALARM_DETAILS = 50901;

    private static string _selectedAlarmName = String.Empty;
    private static MediaType _selectedAlarmMediaType;
    private static string _selectedAlarmSound = String.Empty;
    private static string _selectedAlarmPlaylist = String.Empty;
    private static string _selectedAlarmMessage = String.Empty;

    public static Alarm SelectedAlarm {
      get { return _selectedAlarm; }
      set
      {
        _selectedAlarm = value;
        if (_selectedAlarm != null)
        {
          _selectedAlarmName = _selectedAlarm.Name;
          _selectedAlarmMediaType = _selectedAlarm.MediaType;
          _selectedAlarmSound = _selectedAlarm.Sound;
          _selectedAlarmPlaylist = _selectedAlarm.Playlist;
          _selectedAlarmMessage = _selectedAlarm.Message;
        }
        else
        {
          _selectedAlarmName = "";
          _selectedAlarmMediaType = MediaType.File;
          _selectedAlarmSound = "";
          _selectedAlarmPlaylist = "";
          _selectedAlarmMessage = "";
        }
  
      }
    }
    private static Alarm _selectedAlarm = null;

    #region Constructor

    public GUIAlarmDetails()
    {
      GetID = WINDOW_ALARM_DETAILS;
    }

    #endregion

    #region Private Enumerations

    private enum Controls
    {
      RenameAlarmButton = 3,
      DeleteAlarmButton = 4,
      SaveAlarmButton = 5,
      CancelAlarmButton = 6, 

      EnabledButton = 21,
      RecurringButton = 22,
      WakeUpButton = 23,
      VolumeFadeButton = 24,
      MediaTypeButton = 25,
      
      Monday = 10,
      Tuesday = 11,
      Wednesday = 12,
      Thursday = 13,
      Friday = 14,
      Saturday = 15,
      Sunday = 16,

      AlarmHour = 31,
      AlarmMinute = 32,
      DateDay = 33,
      DateMonth = 34,
      DateYear = 35,


      //MediaListFacade = 19,
      //NoMediaFoundLabel = 85,
      //AlarmTypeButton = 24,
      //DaysEnabledLabel = 25,
      //MessageButton = 30,
      //MediaTypeImage = 31
    }

    #endregion

    #region Overrides

    public override bool Init()
    {
      base.Init();
      GUIAlarm.PublishLabels(Settings.VerboseLogging);
      GUIAlarm.UpdateAlarmDetails(SelectedAlarm);
      return Load(GUIGraphicsContext.Skin + @"\myalarmdetails.xml");
    }

    protected override void OnPageLoad()
    {
      base.OnPageLoad();

      if (!Settings.Alarms.Contains(SelectedAlarm))
      {
        GUIControl.DisableControl(GetID, (int)Controls.DeleteAlarmButton);
      }

      // Load all available translation strings
      foreach (string name in Translation.Strings.Keys)
      {
        GUIAlarm.SetProperty("#MyAlarm.Translation." + name + ".Label", Translation.Strings[name]);
      }
    }

    public override void OnAction(Action action)
    {
      if (action.wID == Action.ActionType.ACTION_CLOSE_DIALOG || action.wID == Action.ActionType.ACTION_PREVIOUS_MENU)
      {
        if (AlarmModified())
        {
          bool doSave = false;
          GUIDialogYesNo dlg = (GUIDialogYesNo)GUIWindowManager.GetWindow((int)GUIWindow.Window.WINDOW_DIALOG_YES_NO);
          if (dlg != null)
          {
            dlg.Reset();
            dlg.SetDefaultToYes(true);
            dlg.SetHeading(Translation.Alarm);
            dlg.SetLine(1, Translation.AlarmWasModified);
            dlg.SetLine(2, Translation.DoYouWantToSaveIt);
            dlg.DoModal(GetID);
            doSave = dlg.IsConfirmed;
          }
          if (doSave)
          {
            SaveAlarm();
            GUIWindowManager.ShowPreviousWindow();
            return;
          }
          else
          {
            UpdateControls();
            SelectedAlarm = null;
            GUIWindowManager.ShowPreviousWindow();
            return;
          }
        }
      }
      base.OnAction(action);
    }

    protected override void OnClicked(int controlId, GUIControl control, Action.ActionType actionType)
    {
      switch (controlId)
      {
        case (int)Controls.CancelAlarmButton:
          UpdateControls();
          SelectedAlarm = null;
          GUIWindowManager.ShowPreviousWindow();
          return;

        case (int)Controls.SaveAlarmButton:
          SaveAlarm();
          GUIWindowManager.ShowPreviousWindow();
          return;

        case (int)Controls.MediaTypeButton:
          ShowMediaTypeMenu();
          GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.MediaType.id", _selectedAlarmMediaType.ToString().Trim(), Settings.VerboseLogging);
          GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.MediaType.localized", Translation.GetMediaType(_selectedAlarmMediaType), Settings.VerboseLogging);
          GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.Sound", _selectedAlarmSound, Settings.VerboseLogging);
          GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.Playlist", _selectedAlarmPlaylist, Settings.VerboseLogging);
          GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.Message", _selectedAlarmMessage, Settings.VerboseLogging);
          break;

        case (int)Controls.RenameAlarmButton:
          string strMessage = _selectedAlarmName ?? string.Empty;
          if (GUIAlarm.GetStringFromKeyboard(ref strMessage) && !String.IsNullOrEmpty(strMessage.Trim()))
          {
            _selectedAlarmName = strMessage;
            GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.Name", _selectedAlarmName.ToString().Trim(), Settings.VerboseLogging);
          }
          break;
        
        case (int)Controls.RecurringButton:
          GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.Recurring", GetControl(controlId).Selected.ToString().Trim(), Settings.VerboseLogging);
          break;

        case (int)Controls.EnabledButton:
          GUIAlarm.SetProperty("#MyAlarm.SelectedAlarm.Enabled", GetControl(controlId).Selected.ToString().Trim(), Settings.VerboseLogging);
          break;

        case (int)Controls.DeleteAlarmButton:
          SelectedAlarm.Delete();
          SelectedAlarm = null;
          GUIWindowManager.ShowPreviousWindow();
          return;

        case (int)Controls.AlarmHour:
          GUISpinControl sc = (GUISpinControl)GetControl(controlId);
          ValidateSpinControl(sc);
          break;
        case (int)Controls.AlarmMinute:
          sc = (GUISpinControl)GetControl(controlId);
          ValidateSpinControl(sc);
          break;

        case (int)Controls.DateDay:
          sc = (GUISpinControl)GetControl(controlId);
          ValidateSpinControl(sc);
          break;
        case (int)Controls.DateMonth:
          sc = (GUISpinControl)GetControl(controlId);
          ValidateSpinControl(sc);
          break;
        case (int)Controls.DateYear:
          sc = (GUISpinControl)GetControl(controlId);
          ValidateSpinControl(sc);
          break;
      }
      base.OnClicked(controlId, control, actionType);
    }

    public override bool OnMessage(GUIMessage message)
    {
      switch (message.Message)
      {
        case GUIMessage.MessageType.GUI_MSG_WINDOW_INIT:
          {
            base.OnMessage(message);
            GUIAlarm.PublishLabels(Settings.VerboseLogging);
            //btnMediaType.RestoreSelection = false;
            InitializeControls();
            //LoadListControl(SelectedAlarm.MediaType);
            return true;
          }
      }
      return base.OnMessage(message);
    }

    #endregion

    #region Base Dialog Members

    public void RenderDlg(float timePassed)
    {
      // render this dialog box
      base.Render(timePassed);
    }

    #endregion

    /*
    #region Dialog helpers

    internal void ShowMessage(string heading, string lines)
    {
      string line1 = null, line2 = null, line3 = null, line4 = null;
      string[] linesArray = lines.Split(new string[] { "\\n" }, StringSplitOptions.None);

      if (linesArray.Length >= 1) line1 = linesArray[0];
      if (linesArray.Length >= 2) line2 = linesArray[1];
      if (linesArray.Length >= 3) line3 = linesArray[2];
      if (linesArray.Length >= 4) line4 = linesArray[3];

      ShowMessage(heading, line1, line2, line3, line4);
    }

    internal void ShowMessage(string heading, string line1, string line2, string line3, string line4)
    {
      GUIDialogOK dialog = (GUIDialogOK)GUIWindowManager.GetWindow((int)GUIWindow.Window.WINDOW_DIALOG_OK);
      dialog.Reset();
      dialog.SetHeading(heading);
      if (line1 != null) dialog.SetLine(1, line1);
      if (line2 != null) dialog.SetLine(2, line2);
      if (line3 != null) dialog.SetLine(3, line3);
      if (line4 != null) dialog.SetLine(4, line4);
      dialog.DoModal(GetID);
    }

    #endregion
    */

    #region Private Methods

    private void ValidateSpinControl(GUISpinControl sc)
    {
      GUISpinControl scday = (GUISpinControl)GetControl((int)Controls.DateDay);
      GUISpinControl scmonth = (GUISpinControl)GetControl((int)Controls.DateMonth);
      GUISpinControl scyear = (GUISpinControl)GetControl((int)Controls.DateYear);

      int daysInMonth = System.Int16.MaxValue;
      if (sc.GetID == (int)Controls.DateDay)
      {
        daysInMonth = System.DateTime.DaysInMonth(scyear.Value, scmonth.Value) + 1;
      }
      
      if (sc.Value == Math.Min(sc.GetMaximum(), daysInMonth))
      {
        sc.Value = sc.GetMinimum() + 1;
        sc.SelectedButton = GUISpinControl.SpinSelect.SPIN_BUTTON_UP;
      }
      else if (sc.Value == sc.GetMinimum())
      {
        sc.Value = Math.Min(sc.GetMaximum(), daysInMonth) - 1;
        sc.SelectedButton = GUISpinControl.SpinSelect.SPIN_BUTTON_DOWN;
      }

      if (sc.GetID == (int)Controls.DateMonth || sc.GetID == (int)Controls.DateYear)
      {
        daysInMonth = System.DateTime.DaysInMonth(scyear.Value, scmonth.Value);
        if (scday.Value > daysInMonth)
          scday.Value = daysInMonth;
      }

    }

    #region context menus for media type browsing

    private void ShowMediaTypeMenu()
    {
      GUIDialogMenu dialog = (GUIDialogMenu)GUIWindowManager.GetWindow((int)Window.WINDOW_DIALOG_MENU);
      if (dialog == null) return;

      dialog.Reset();
      dialog.SetHeading(Translation.MediaType); // mediatype

      int currID = 1;

      // add item for each mediatype
      GUIListItem fileItem = new GUIListItem(Translation.File + " ...");
      fileItem.ItemId = currID++;
      dialog.Add(fileItem);

      GUIListItem playlistItem = new GUIListItem(Translation.Playlist + " ...");
      playlistItem.ItemId = currID++;
      dialog.Add(playlistItem);

      GUIListItem messageItem = new GUIListItem(Translation.Message + " ...");
      messageItem.ItemId = currID++;
      dialog.Add(messageItem);

      // set focus to current mediatype
      switch (_selectedAlarmMediaType)
      {
        case MediaType.File:
          dialog.SelectedId = fileItem.ItemId;
          break;

        case MediaType.PlayList:
          dialog.SelectedId = playlistItem.ItemId;
          break;

        case MediaType.Message:
          dialog.SelectedId = messageItem.ItemId;
          break;
      }

      //dialog.DoModal(GUIWindowManager.ActiveWindow);
      dialog.DoModal(GetID);

      if (dialog.SelectedId == fileItem.ItemId)
      {
        ShowSoundFileMenu();
      }
      else if (dialog.SelectedId == playlistItem.ItemId)
      {
        ShowPlaylistMenu();
      }
      else if (dialog.SelectedId == messageItem.ItemId)
      {
        ShowMessageInput();
      }
    }


    private static List<GUIListItem> GetFileItemList(MediaType mediaType)
    {
      VirtualDirectory directory = new VirtualDirectory();
      List<GUIListItem> itemlist;

      if (mediaType == MediaType.File)
      {
        directory.SetExtensions(Utils.AudioExtensions);
        itemlist = directory.GetDirectoryExt(Settings.SoundPath);
      }
      else if (mediaType == MediaType.PlayList)
      {
        foreach (string ext in Settings.PlaylistExtensions)
          directory.AddExtension(ext);
        itemlist = directory.GetDirectoryExt(Settings.PlaylistPath);
      }
      else
        throw new ArgumentException("GetFileItemList can be retrieved only for File and Playlists");

      return itemlist.Where(item => !item.IsFolder).ToList();
    }

    private void ShowSoundFileMenu()
    {
      // get all file items
      List<GUIListItem> itemlist = GetFileItemList(MediaType.File);
      if (itemlist.Count == 0)
      {
        GUIAlarm.ShowDialog(Translation.Error, String.Format(Translation.NoFilesFound, Settings.SoundPath));
        return;
      }

      GUIDialogMenu dialog = (GUIDialogMenu)GUIWindowManager.GetWindow((int)Window.WINDOW_DIALOG_MENU);
      if (dialog == null) return;

      dialog.Reset();
      dialog.SetHeading(Translation.File); // mediatype

      foreach (GUIListItem item in itemlist)
      {
        GUIListItem pItem = new GUIListItem(item.FileInfo.Name);
        // highlight current value
        if (pItem.Label == _selectedAlarmSound)
          pItem.Selected = true;
        dialog.Add(pItem);
      }

      // focus current value
      dialog.SelectedLabel = dialog.IndexOfItem(_selectedAlarmSound);

      // show dialog
      dialog.DoModal(GetID);
      if (dialog.SelectedLabel < 0) return;

      // an entry has been selected, set new settings to alarm
      _selectedAlarmMediaType = MediaType.File;
      _selectedAlarmSound = dialog.SelectedLabelText;
    }

    private void ShowPlaylistMenu()
    {
      // get all playlist items
      List<GUIListItem> itemlist = GetFileItemList(MediaType.PlayList);
      if (itemlist.Count == 0)
      {
        GUIAlarm.ShowDialog(Translation.Error, String.Format(Translation.NoPlaylistsFound, Settings.PlaylistPath));
        return;
      }

      GUIDialogMenu dialog = (GUIDialogMenu)GUIWindowManager.GetWindow((int)Window.WINDOW_DIALOG_MENU);
      if (dialog == null) return;

      dialog.Reset();
      dialog.SetHeading(Translation.Playlist); // mediatype

      foreach (GUIListItem item in itemlist)
      {
        GUIListItem pItem = new GUIListItem(item.FileInfo.Name);
        // highlight current value
        if (pItem.Label == _selectedAlarmPlaylist)
          pItem.Selected = true;
        dialog.Add(pItem);
      }

      // focus current value
      dialog.SelectedLabel = dialog.IndexOfItem(_selectedAlarmPlaylist);

      // show dialog
      dialog.DoModal(GetID);
      if (dialog.SelectedLabel < 0) return;

      // an entry has been selected, set new settings to alarm
      _selectedAlarmMediaType = MediaType.PlayList;
      _selectedAlarmPlaylist = dialog.SelectedLabelText;
    }

    private void ShowMessageInput()
    {
      string strMessage = _selectedAlarmMessage ?? string.Empty;
      if (GUIAlarm.GetStringFromKeyboard(ref strMessage) && !String.IsNullOrEmpty(strMessage.Trim()))
      {
        // an entry has been selected, set new settings to alarm
        _selectedAlarmMediaType = MediaType.Message;
        _selectedAlarmMessage = strMessage;
      }
    }

    #endregion

    private void UpdateControls()
    {
      GUIAlarm.UpdateAlarmDetails(SelectedAlarm);

      (GetControl((int) Controls.EnabledButton)).Selected = SelectedAlarm.Enabled;
      (GetControl((int) Controls.RecurringButton)).Selected = SelectedAlarm.Recurring;

      ((GUISpinControl) GetControl((int) Controls.AlarmHour)).Value = SelectedAlarm.Time.Hour;
      ((GUISpinControl) GetControl((int) Controls.AlarmMinute)).Value = SelectedAlarm.Time.Minute;

      ((GUISpinControl) GetControl((int) Controls.DateDay)).Value = SelectedAlarm.Time.Day;
      ((GUISpinControl) GetControl((int) Controls.DateMonth)).Value = SelectedAlarm.Time.Month;
      ((GUISpinControl) GetControl((int) Controls.DateYear)).Value = SelectedAlarm.Time.Year;

      (GetControl((int) Controls.Monday)).Selected = SelectedAlarm.Mon;
      (GetControl((int) Controls.Tuesday)).Selected = SelectedAlarm.Tue;
      (GetControl((int) Controls.Wednesday)).Selected = SelectedAlarm.Wed;
      (GetControl((int) Controls.Thursday)).Selected = SelectedAlarm.Thu;
      (GetControl((int) Controls.Friday)).Selected = SelectedAlarm.Fri;
      (GetControl((int) Controls.Saturday)).Selected = SelectedAlarm.Sat;
      (GetControl((int) Controls.Sunday)).Selected = SelectedAlarm.Sun;

      (GetControl((int) Controls.VolumeFadeButton)).Selected = SelectedAlarm.VolumeFade;
      (GetControl((int) Controls.WakeUpButton)).Selected = SelectedAlarm.Wakeup;
    }

    /// <summary>
    /// Loads my alarm settings from the profile xml.
    /// </summary>
    private void InitializeControls()
    {
      ((GUISpinControl)GetControl((int)Controls.AlarmHour)).SetRange(-1, 24);
      ((GUISpinControl)GetControl((int)Controls.AlarmMinute)).SetRange(-1, 60);
      ((GUISpinControl)GetControl((int)Controls.DateDay)).SetRange(0, 32);
      ((GUISpinControl)GetControl((int)Controls.DateMonth)).SetRange(0, 13);
      ((GUISpinControl)GetControl((int)Controls.DateYear)).SetRange(2005, 2099);

      UpdateControls();
    }

    private bool AlarmModified()
    {
      if (SelectedAlarm.Enabled != GetControl((int)Controls.EnabledButton).Selected)
        return true;

      if (SelectedAlarm.Name != _selectedAlarmName)
        return true;

      if (SelectedAlarm.Recurring != GetControl((int)Controls.RecurringButton).Selected)
        return true;

      GUISpinControl schour = (GUISpinControl)GetControl((int)Controls.AlarmHour);
      GUISpinControl scminute = (GUISpinControl)GetControl((int)Controls.AlarmMinute);
      GUISpinControl scday = (GUISpinControl)GetControl((int)Controls.DateDay);
      GUISpinControl scmonth = (GUISpinControl)GetControl((int)Controls.DateMonth);
      GUISpinControl scyear = (GUISpinControl)GetControl((int)Controls.DateYear);
      if (SelectedAlarm.Time != new DateTime(scyear.Value, scmonth.Value, scday.Value, schour.Value, scminute.Value, 0))
        return true;

      if (SelectedAlarm.Mon != GetControl((int)Controls.Monday).Selected)
         return true;
      if (SelectedAlarm.Tue != GetControl((int)Controls.Tuesday).Selected)
         return true;
      if (SelectedAlarm.Wed != GetControl((int)Controls.Wednesday).Selected)
         return true;
      if (SelectedAlarm.Thu != GetControl((int)Controls.Thursday).Selected)
         return true;
      if (SelectedAlarm.Fri != GetControl((int)Controls.Friday).Selected)
         return true;
      if (SelectedAlarm.Sat != GetControl((int)Controls.Saturday).Selected)
         return true;
      if (SelectedAlarm.Sun != GetControl((int)Controls.Sunday).Selected)
         return true;

      if (SelectedAlarm.VolumeFade != GetControl((int)Controls.VolumeFadeButton).Selected)
        return true;

      if (SelectedAlarm.Wakeup != GetControl((int)Controls.WakeUpButton).Selected)
        return true;

      if (SelectedAlarm.MediaType != _selectedAlarmMediaType)
        return true;

      if (SelectedAlarm.Sound != _selectedAlarmSound)
        return true;

      if (SelectedAlarm.Playlist != _selectedAlarmPlaylist)
        return true;

      if (SelectedAlarm.Message != _selectedAlarmMessage)
        return true;

      return false;
    }

    private void SaveAlarm()
    {
      SelectedAlarm.Enabled = GetControl((int)Controls.EnabledButton).Selected;

      SelectedAlarm.Name = _selectedAlarmName;

      SelectedAlarm.Recurring = GetControl((int)Controls.RecurringButton).Selected;

      GUISpinControl schour = (GUISpinControl)GetControl((int)Controls.AlarmHour);
      GUISpinControl scminute = (GUISpinControl)GetControl((int)Controls.AlarmMinute);
      GUISpinControl scday = (GUISpinControl)GetControl((int)Controls.DateDay);
      GUISpinControl scmonth = (GUISpinControl)GetControl((int)Controls.DateMonth);
      GUISpinControl scyear = (GUISpinControl)GetControl((int)Controls.DateYear);
      SelectedAlarm.Time = new DateTime(scyear.Value, scmonth.Value, scday.Value,
                                       schour.Value, scminute.Value, 0);

      SelectedAlarm.Mon = GetControl((int)Controls.Monday).Selected;
      SelectedAlarm.Tue = GetControl((int)Controls.Tuesday).Selected;
      SelectedAlarm.Wed = GetControl((int)Controls.Wednesday).Selected;
      SelectedAlarm.Thu = GetControl((int)Controls.Thursday).Selected;
      SelectedAlarm.Fri = GetControl((int)Controls.Friday).Selected;
      SelectedAlarm.Sat = GetControl((int)Controls.Saturday).Selected;
      SelectedAlarm.Sun = GetControl((int)Controls.Sunday).Selected;

      SelectedAlarm.VolumeFade = GetControl((int)Controls.VolumeFadeButton).Selected;

      SelectedAlarm.Wakeup = GetControl((int)Controls.WakeUpButton).Selected;

      SelectedAlarm.MediaType = _selectedAlarmMediaType;
      SelectedAlarm.Sound = _selectedAlarmSound;
      SelectedAlarm.Playlist = _selectedAlarmPlaylist;
      SelectedAlarm.Message = _selectedAlarmMessage;

      SelectedAlarm.Save();

      UpdateControls();
    }

    #endregion

    #region IDisposable Members

    public override void Dispose()
    {
      base.Dispose();
      //if (SelectedAlarm != null)
      //  SelectedAlarm.Dispose();
    }

    #endregion
  }
}