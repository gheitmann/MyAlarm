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
using System.Linq;
using System.Reflection;
using System.Threading;
using MediaPortal.Configuration;
using MediaPortal.Dialogs;
using MediaPortal.GUI.Library;
using MediaPortal.Profile;
using MediaPortal.Services;
using TvEngine.PowerScheduler.Interfaces;
using Action=MediaPortal.GUI.Library.Action;
using Log=MediaPortal.ServiceImplementations.Log;
using XMLSetting = MediaPortal.Profile.Settings;

namespace MyAlarm
{
  /// <summary>
  /// Window for displaying and managing alarms.
  /// </summary>
  [PluginIcons("MyAlarm.Alarm.png", "MyAlarm.Alarm_disabled.png")]
  public class GUIAlarm : GUIWindow, ISetupForm, IShowPlugin, IWakeupHandler, IDisposable
  {
    private enum Controls
    {
      NewAlarmButton = 2,
      RenameAlarmButton = 3,
      DeleteAlarmButton = 4,

      AlarmList = 50,
    }

    #region Constants

    internal const int WINDOW_ALARM = 50900;

    public const string DESCRIPTION = "This plugin plays a file or playlist to wake you up in the morning.";

    #endregion

    #region Variables

    private Alarm _selectedAlarm;
    private int _selectedIndex;

    [SkinControl(50)] private GUIFacadeControl _facade = null;

    #endregion

    #region Constructor

    public GUIAlarm()
    {
      GetID = WINDOW_ALARM;
    }

    #endregion

    #region Properties

    public Alarm SelectedAlarm
    {
      get { return _selectedAlarm; }
      set
      {
        if (_selectedAlarm != value)
        {
          UpdateSelectedAlarm(value);
          SyncToFacade();
        }
        if (value != null)
          GUIControl.EnableControl(GetID, (int)Controls.DeleteAlarmButton);
        else
          GUIControl.DisableControl(GetID, (int)Controls.DeleteAlarmButton);
      }
    }

    public int SelectedIndex
    {
      get { return _selectedIndex; }
      set { _selectedIndex = value; }
    }

    #endregion

    #region Overrides

    public override bool Init()
    {
      base.Init();

      Settings.Load(true);

      new Thread(RegisterWakeupHandler).Start();

      return Load(GUIGraphicsContext.Skin + @"\myalarm.xml");
    }

    private void RegisterWakeupHandler()
    {
      int counter = 0;
      while (!GlobalServiceProvider.Instance.IsRegistered<IPowerScheduler>())
      {
        if (counter < 60)
          counter++;
        else
        {
          Log.Warn(
            "{0}: RegisterWakeupHandler Timeout! PowerSchedulerClientPlugin was not found or loaded correctly. Waking up PC for alarms won't be possible.");
          return;
        }

        Thread.Sleep(1000);
      }

      GlobalServiceProvider.Instance.Get<IPowerScheduler>().Register(this);
    }

    public override void OnAction(Action action)
    {
      switch (action.wID)
      {
        case Action.ActionType.ACTION_PREVIOUS_MENU:
          {
            GUIWindowManager.ShowPreviousWindow();
            return;
          }
      }

      base.OnAction(action);
    }
    
    protected override void OnPageLoad()
    {
      base.OnPageLoad();

      if (GUIAlarmDetails.SelectedAlarm != null)
      {
        SelectedAlarm = GUIAlarmDetails.SelectedAlarm;
        GUIAlarmDetails.SelectedAlarm = null;
      }
      else if (!Settings.Alarms.Contains(SelectedAlarm))
        SelectedAlarm = null;
      else if (SelectedAlarm != null)
        UpdateAlarmDetails(SelectedAlarm);

      ReloadFacade();

      UpdateAlarmDetails();

      // Load all available translation strings
      foreach (string name in Translation.Strings.Keys)
      {
        SetProperty("#MyAlarm.Translation." + name + ".Label", Translation.Strings[name]);
      }
    }

    protected override void OnShowContextMenu()
    {
      if (SelectedAlarm == null) return;

      GUIDialogMenu dlg = (GUIDialogMenu)GUIWindowManager.GetWindow((int)GUIWindow.Window.WINDOW_DIALOG_MENU);
      dlg.Reset();
      dlg.SetHeading(Translation.Alarm + ": " + SelectedAlarm.Name);
      dlg.Add(Translation.EditAlarm);
      dlg.Add(Translation.DeleteAlarm);
      dlg.DoModal(GUIWindowManager.ActiveWindow);

      switch (dlg.SelectedLabel)
      {
        case 0:
          GUIAlarmDetails.SelectedAlarm = SelectedAlarm;
          GUIWindowManager.ActivateWindow(GUIAlarmDetails.WINDOW_ALARM_DETAILS);
          break;
        
        case 1:
          SelectedAlarm.Delete();
          SelectedAlarm = null;
          ReloadFacade();
          break;

        default:
          break;
      }
    }

    public override bool OnMessage(GUIMessage message)
    {
      switch (message.Message)
      {
        case GUIMessage.MessageType.GUI_MSG_USER:
          {
            if (message.TargetWindowId == WINDOW_ALARM && message.SenderControlId == WINDOW_ALARM && message.Param1 == 1)
            {
              UpdateAlarmDetails();
              if (message.Object != null)
              {
                for (int i = 0; i < _facade.Count; i++)
                {
                  if (_facade[i].MusicTag == message.Object)
                  {
                    _facade[i].IsRemote = !((Alarm)message.Object).Enabled;
                    break;
                  }
                }
              }
            }
            break;
          }
      }
      return base.OnMessage(message);
    }

    protected override void OnClicked(int controlId, GUIControl control, Action.ActionType actionType)
    {
      switch (controlId)
      {
        case (int)Controls.AlarmList:
          if (actionType != Action.ActionType.ACTION_SELECT_ITEM) break;
          if (SelectedAlarm == null) break;
          GUIAlarmDetails.SelectedAlarm = SelectedAlarm;
          GUIWindowManager.ActivateWindow(GUIAlarmDetails.WINDOW_ALARM_DETAILS);
          break;

        case (int)Controls.NewAlarmButton:
          GUIAlarmDetails.SelectedAlarm = new Alarm
          {
            Name = Translation.NewAlarm + " " + (Settings.Alarms.Count + 1).ToString()
          };
          GUIWindowManager.ActivateWindow(GUIAlarmDetails.WINDOW_ALARM_DETAILS);
          break;

        //case (int)Controls.RenameAlarmButton:
        //  string strName = SelectedAlarm.Name;
        //  GetStringFromKeyboard(ref strName);
        //  if (!String.IsNullOrEmpty(strName))
        //  {
        //    SelectedAlarm.Name = strName;
        //    GUIControl.FocusControl(GetID, iControl);
        //  }
        //  UpdateAlarmDetails(SelectedAlarm);
        //  break;

        case (int)Controls.DeleteAlarmButton:
          SelectedAlarm.Delete();
          SelectedAlarm = null;
          ReloadFacade();
          break;
      }
      base.OnClicked(controlId, control, actionType);
    }

    #endregion

    #region Facade Management Methods

    /// <summary>
    /// populates the alarmlist from settings to the facade
    /// </summary>
    public void ReloadFacade()
    {
      if (_facade == null) return;

      _facade.Clear();

      foreach (Alarm alarm in Settings.Alarms)
      {
        GUIListItem currItem = new GUIListItem();
        currItem.Label = alarm.Name;

        currItem.MusicTag = alarm;
        //currItem.Shaded = !alarm.Enabled; // Shaded does not work as intended... ?
        currItem.IsRemote = !alarm.Enabled;
        currItem.OnItemSelected += OnAlarmItemSelected;

        // add the listitem
        _facade.Add(currItem);
      }

      // if nothing is selected, select first item
      if (SelectedAlarm == null && Settings.Alarms.Count > 0)
        SelectedAlarm = Settings.Alarms[0];
      else if (Settings.Alarms.Count == 0)
        SelectedAlarm = null;

      if (_facade.Count > 0)
        GUIControl.FocusControl(GetID, _facade.GetID);
      else
        GUIControl.FocusControl(GetID, _defaultControlId);

      // reapply the current selection
      SyncToFacade();
    }

    /// <summary>
    /// Updates the selected index on the _facade linked to the selected alarm
    /// </summary>
    public void SyncToFacade()
    {
      if (_facade == null) return;
      if (SelectedAlarm == null) return;

      int? desiredIndex = null;
      for (int i = 0; i < _facade.Count; i++)
      {
        if (_facade[i].MusicTag == SelectedAlarm)
        {
          desiredIndex = i;
          break;
        }
      }

      int setIndex = _selectedIndex;
      if (desiredIndex != null && desiredIndex != _selectedIndex)
        setIndex = (int) desiredIndex;

      _facade.SelectedListItemIndex = setIndex;

      LogVerbose("SyncToFacade() SelectedIndex={0}", setIndex);
    }

    /// <summary>
    /// Updates the selected alarm linked to the selected index on the _facade
    /// </summary>
    public void SyncFromFacade()
    {
      if (_facade == null) return;
      if (_facade.SelectedListItem == null) return;

      _selectedIndex = _facade.SelectedListItemIndex;

      Alarm selectedAlarmInFacade = _facade.SelectedListItem.MusicTag as Alarm;

      if (SelectedAlarm != selectedAlarmInFacade)
        UpdateSelectedAlarm(selectedAlarmInFacade);
    }

    // triggered when a movie was selected on the _facade
    public void OnAlarmItemSelected(GUIListItem item, GUIControl parent)
    {
      // if this is not a message from the _facade, exit
      if (parent != _facade && parent != _facade.ListLayout) return;

      SyncFromFacade();
    }

    /// <summary>
    /// Updates the selected movie
    /// </summary>
    /// <param name="alarm"></param>
    private void UpdateSelectedAlarm(Alarm alarm)
    {
      _selectedAlarm = alarm;

      // log the change
      if (SelectedAlarm != null)
        LogVerbose("SelectedAlarm changed: " + SelectedAlarm.Name);
      else
        LogVerbose("SelectedAlarm changed: null");

      // notify any listeners
      UpdateAlarmDetails();
    }

    #endregion

    #region Skin and Property Settings

    private void UpdateAlarmDetails()
    {
      UpdateAlarmDetails(SelectedAlarm);

      if (SelectedAlarm == null) return;

      // calculate and publish the selected index in the _facade
      int selectedIndex = _facade.SelectedListItemIndex + 1;
      SetProperty("#MyAlarm.SelectedIndex", selectedIndex.ToString());
    }

    internal static void UpdateAlarmDetails(Alarm selectedAlarm)
    {
      if (selectedAlarm == null)
      {
        PublishDetails(typeof(Alarm), "SelectedAlarm");
      }
      else
      {
        PublishDetails(selectedAlarm, "SelectedAlarm");
      }
    }

    internal static void SetProperty(string property, string value)
    {
      SetProperty(property, value, Settings.VerboseLogging);
    }

    internal static void SetProperty(string property, string value, bool forceLogging)
    {
      if (property == null)
        return;

      try
      {
        LogVerbose(property + " = \"" + value + "\"");
      }
      catch (Exception e)
      {
        if (e is ThreadAbortException)
          throw;

        Log.Warn("Internal .NET error from dictionary class!");
      }

      //// If the value is empty always add a space
      //// otherwise the property will keep 
      //// displaying it's previous value
      if (String.IsNullOrEmpty(value))
        value = " ";

      GUIPropertyManager.SetProperty(property, value);
    }

    internal static void PublishLabels()
    {
      PublishLabels(Settings.VerboseLogging);
    }

    internal static void PublishLabels(bool forceLogging)
    {
      SetProperty("#currentmodule", Translation.Alarm, forceLogging);
      //GUIPropertyManager.SetProperty("#currentmodule", GUILocalizeStrings.Get(850) + @"/" + CurrentAlarm.Name);
    }

    /// <summary>
    /// Publishes standard object details to the skin
    /// </summary>
    /// <param name="obj">any object derived from databasetable</param>
    /// <param name="prefix">prefix for the generated skin properties</param>
    private static void PublishDetails(object obj, string prefix)
    {
      PublishDetails(obj, prefix, Settings.VerboseLogging);
    }

    /// <summary>
    /// Publishes standard object details to the skin
    /// </summary>
    /// <param name="type">any object derived from databasetable</param>
    /// <param name="prefix">prefix for the generated skin properties</param>
    private static void PublishDetails(Type type, string prefix)
    {
      PublishDetails(type, prefix, Settings.VerboseLogging);
    }

    /// <summary>
    /// Publishes standard object details to the skin
    /// </summary>
    /// <param name="type">any object type derived from databasetable</param>
    /// <param name="prefix">prefix for the generated skin properties</param>
    /// <param name="forceLogging">indicate wether to log all properties</param>
    private static void PublishDetails(Type type, string prefix, bool forceLogging)
    {
      // get all properties
      PropertyInfo[] propertyInfos = type.GetProperties();
      // write property names and values
      foreach (PropertyInfo propertyInfo in propertyInfos)
      {
        string propertyStr;

        if (propertyInfo.PropertyType == typeof(System.DateTime))
        {
          propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;

          SetProperty(propertyStr + ".datetime", String.Empty, forceLogging);
          SetProperty(propertyStr + ".longdate", String.Empty, forceLogging);
          SetProperty(propertyStr + ".longtime", String.Empty, forceLogging);
          SetProperty(propertyStr + ".shortdate", String.Empty, forceLogging);
          SetProperty(propertyStr + ".shorttime", String.Empty, forceLogging);
        }
        else if (propertyInfo.PropertyType == typeof(MyAlarm.MediaType))
        {
          propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;

          SetProperty(propertyStr + ".id", String.Empty, forceLogging);
          SetProperty(propertyStr + ".localized", String.Empty, forceLogging);
        }
        else
        {
          switch (propertyInfo.Name)
          {
            case "Mon":
              goto case "DayOfWeek";
            case "Tue":
              goto case "DayOfWeek";
            case "Wed":
              goto case "DayOfWeek";
            case "Thu":
              goto case "DayOfWeek";
            case "Fri":
              goto case "DayOfWeek";
            case "Sat":
              goto case "DayOfWeek";
            case "Sun":
              goto case "DayOfWeek";
            case "DayOfWeek":
              propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;

              SetProperty(propertyStr + ".enabled", "", forceLogging);
              SetProperty(propertyStr + ".LongLocalized", String.Empty, forceLogging);
              SetProperty(propertyStr + ".ShortLocalized", String.Empty, forceLogging);
              break;

            default:
              propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;
              SetProperty(propertyStr, String.Empty, forceLogging);
              break;
          }
        }
      }
    }

    /// <summary>
    /// Publishes standard object details to the skin
    /// </summary>
    /// <param name="obj">any object derived from databasetable</param>
    /// <param name="prefix">prefix for the generated skin properties</param>
    /// <param name="forceLogging">indicate wether to log all properties</param>
    private static void PublishDetails(object obj, string prefix, bool forceLogging)
    {
      if (obj == null)
        return;

      Type tableType = obj.GetType();
      // get all properties
      PropertyInfo[] propertyInfos = tableType.GetProperties();
      // write property names and values
      foreach (PropertyInfo propertyInfo in propertyInfos)
      {
        string propertyStr;
        string valueStr;

        // for string lists, lets do some nice formating
        object value = propertyInfo.GetValue(obj, null);
        if (value == null)
        {
          propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;
          SetProperty(propertyStr, "", forceLogging);
        }
        else if (value is IList)
        {
          //IList list = value as IList;
          //for (int i = 0; i < list.Count; i++)
          //{
          //  Log.Info("{0}: {1}{3}  =  {2}", PLUGIN_NAME, propertyInfo.Name, list[i].ToString(), i);
          //}
        }
        else if (value is DateTime)
        {
          propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;

          DateTime valueDateTime = (DateTime)propertyInfo.GetValue(obj, null);
          if (valueDateTime != DateTime.MinValue)
          {
            SetProperty(propertyStr + ".datetime", valueDateTime.ToString(), forceLogging);
            SetProperty(propertyStr + ".longdate", valueDateTime.ToLongDateString(), forceLogging);
            SetProperty(propertyStr + ".longtime", valueDateTime.ToLongTimeString(), forceLogging);
            SetProperty(propertyStr + ".shortdate", valueDateTime.ToShortDateString(), forceLogging);
            SetProperty(propertyStr + ".shorttime", valueDateTime.ToShortTimeString(), forceLogging);
          }
          else
          {
            SetProperty(propertyStr + ".datetime", String.Empty, forceLogging);
            SetProperty(propertyStr + ".longdate", String.Empty, forceLogging);
            SetProperty(propertyStr + ".longtime", String.Empty, forceLogging);
            SetProperty(propertyStr + ".shortdate", String.Empty, forceLogging);
            SetProperty(propertyStr + ".shorttime", String.Empty, forceLogging);
          }
        }
        else if (value is MediaType)
        {
          // rename the "user" field to "username" to prevent overlapping variable names
          propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;
          valueStr = propertyInfo.GetValue(obj, null).ToString().Trim();

          MediaType mediaType = (MediaType)Enum.Parse(typeof (MediaType), valueStr);
          string valueStrLocalized = Translation.GetMediaType(mediaType);

          SetProperty(propertyStr + ".id", valueStr, forceLogging);
          SetProperty(propertyStr + ".localized", valueStrLocalized, forceLogging);
        }
        else
        {
          DayOfWeek dayOfWeek = DayOfWeek.Monday;

          switch (propertyInfo.Name)
          {
            case "Mon":
              dayOfWeek = DayOfWeek.Monday;
              goto case "DayOfWeek";
            case "Tue":
              dayOfWeek = DayOfWeek.Tuesday;
              goto case "DayOfWeek";
            case "Wed":
              dayOfWeek = DayOfWeek.Wednesday;
              goto case "DayOfWeek";
            case "Thu":
              dayOfWeek = DayOfWeek.Thursday;
              goto case "DayOfWeek";
            case "Fri":
              dayOfWeek = DayOfWeek.Friday;
              goto case "DayOfWeek";
            case "Sat":
              dayOfWeek = DayOfWeek.Saturday;
              goto case "DayOfWeek";
            case "Sun":
              dayOfWeek = DayOfWeek.Sunday;
              goto case "DayOfWeek";
            case "DayOfWeek":
              propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;
              valueStr = propertyInfo.GetValue(obj, null).ToString().Trim();

              SetProperty(propertyStr + ".enabled", valueStr, forceLogging);
              if ((bool)value)
              {
                SetProperty(propertyStr + ".LongLocalized", Translation.GetDayName(dayOfWeek), forceLogging);
                SetProperty(propertyStr + ".ShortLocalized", Translation.GetShortestDayName(dayOfWeek), forceLogging);
              }
              else
              {
                SetProperty(propertyStr + ".LongLocalized", String.Empty, forceLogging);
                SetProperty(propertyStr + ".ShortLocalized", String.Empty, forceLogging);
              }
              break;

            default:
              propertyStr = "#MyAlarm." + prefix + "." + propertyInfo.Name;
              valueStr = propertyInfo.GetValue(obj, null).ToString().Trim();
              SetProperty(propertyStr, valueStr, forceLogging);
              break;
          }
        }
      }
    }

    #endregion

    #region Dialog helpers

    /// <summary>
    /// Gets the input from the virtual keyboard window
    /// </summary>
    /// <param name="strLine"></param>
    public static bool GetStringFromKeyboard(ref string strLine)
    {
      VirtualKeyboard keyboard = (VirtualKeyboard)GUIWindowManager.GetWindow((int)Window.WINDOW_VIRTUAL_KEYBOARD);
      if (null == keyboard) return false;

      keyboard.Reset();
      keyboard.Text = strLine;
      keyboard.DoModal(GUIWindowManager.ActiveWindow);

      if (keyboard.IsConfirmed)
      {
        strLine = keyboard.Text;
        return true;
      }
      
      return false;
    }

    /// <summary>
    /// Shows the Custom Dialog
    /// </summary>
    internal static void ShowDialog(string heading, string lines)
    {
      GUIDialogOK dlgOK = (GUIDialogOK)GUIWindowManager.GetWindow((int)GUIWindow.Window.WINDOW_DIALOG_OK);
      if (dlgOK == null) return;

      dlgOK.Reset();

      dlgOK.SetHeading(heading);
      
      int lineid = 1;
      foreach (string line in lines.Split(new string[] { "\\n" }, StringSplitOptions.None))
      {
        dlgOK.SetLine(lineid, line);
        lineid++;
      }
      for (int i=lineid; i<=4; i++)
        dlgOK.SetLine(i, "");

      dlgOK.DoModal(WINDOW_ALARM);
    }

    #endregion

    #region ISetupForm Member

    public string Author()
    {
      return "SilentException, chefkoch";
    }

    public bool CanEnable()
    {
      return true;
    }

    public string Description()
    {
      return DESCRIPTION;
    }

    public bool DefaultEnabled()
    {
      return false;
    }

    public bool GetHome(out string strButtonText, out string strButtonImage, out string strButtonImageFocus,
                        out string strPictureImage)
    {
      strButtonText = GUILocalizeStrings.Get(850); //My Alarm
      strButtonImage = "";
      strButtonImageFocus = "";
      strPictureImage = "hover_my alarm.png";
      return true;
    }

    public int GetWindowId()
    {
      return WINDOW_ALARM;
    }

    public bool HasSetup()
    {
      return true;
    }

    public string PluginName()
    {
      return Settings.PLUGIN_NAME;
    }

    public void ShowPlugin()
    {
      SetupForm config = new SetupForm();
      config.ShowDialog();
    }

    #endregion

    #region IShowPlugin Members

    public bool ShowDefaultHome()
    {
      return false;
    }

    #endregion

    #region IWakeupHandler Member

    private static int _wakeupInterval;

    /// <summary>
    /// Gets the DateTime for the next active alarm to wake up the pc.
    /// </summary>
    /// <param name="earliestWakeupTime">Interface parameter for PowerScheduler - defines when the next wake up can start</param>
    /// <returns>DateTime</returns>
    public DateTime GetNextWakeupTime(DateTime earliestWakeupTime)
    {
      //LogVerbose("GetNextWakeupTime({0})", earliestWakeupTime);
      if (Settings.Alarms == null)
      {
        Log.Error("{0}: _alarms = null", Settings.PLUGIN_NAME);
        return DateTime.MaxValue;
      }

      //load wakeupInterval value if not there (different to powerscheduler's)
      if (_wakeupInterval == 0)
      {
        using (XMLSetting xmlreader = new MPSettings())
        {
          _wakeupInterval = xmlreader.GetValueAsInt("alarm", "wakeupInterval", 2);
        }
      }

      //make the starting off nextdatetime a year away so earlier (real alarm trigger) times can be compared
      IEnumerable<Alarm> wakeupAlarms = Settings.Alarms.Where(a => a.Enabled && a.Wakeup);
      //LogVerbose("wakeupAlarms.Count() = {0}", wakeupAlarms.Count());
      if (wakeupAlarms.Count() == 0)
        return DateTime.MaxValue;


      DateTime nextStartTime = wakeupAlarms.Min(a => a.NextAlarmTriggerTime);
      //LogVerbose("nextStartTime = {0}", nextStartTime);
      return nextStartTime;

      //= LoadedAlarms.min persons.Count(p => p.Alter > 22);

      //foreach (Alarm a in _Alarms)
      //{
      //  //alarm must be enabled and set to wake up the pc.
      //  if (a.Enabled && a.Wakeup)
      //  {
      //    DateTime tmpNextAlarmTriggerTime = a.NextAlarmTriggerTime;

      //    if (DateTime.Compare(tmpNextAlarmTriggerTime, earliestStartTime) >= 0)
      //    {
      //      if (DateTime.Compare(tmpNextAlarmTriggerTime, NextStartTime) < 0)
      //      {
      //        NextStartTime = new DateTime(tmpNextAlarmTriggerTime.Ticks);
      //      }

      //      //reset disallowshutdown flag
      //      //a.DisallowShutdown = false;  //needed?
      //    }
      //    else if (DateTime.Compare(tmpNextAlarmTriggerTime, DateTime.Now) >= 0)
      //    {
      //      //next alarm is before the earliestStartTime, so disallowshutdown
      //      a.DisallowShutdown = true;
      //    }
      //  }
      //}

      ////MediaPortal.GUI.Library.Log.Info("Alarm: next alarm trigger time: {0}", NextStartTime.ToString());

      ////account for the wakeup interval
      //return NextStartTime.AddMinutes(-_wakeupInterval);
    }

    public string HandlerName
    {
      get { return Settings.PLUGIN_NAME; }
    }

    #endregion

    #region IDisposable Member

    public override void Dispose()
    {
        base.Dispose();
    }

    #endregion

    internal static void LogVerbose(string format, params object[] arg)
    {
      if (!Settings.VerboseLogging) return;

      Log.Debug(Settings.PLUGIN_NAME + ": " + format, arg);
    }
  }
}