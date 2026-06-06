using CommunityToolkit.Mvvm.ComponentModel;
using PylonUpdater.Core.Localization;

namespace PylonUpdater.App;

/// <summary>
/// Central, change-notifying string table bound throughout the UI (<c>{Binding L.Xxx}</c>).
/// On language change call <see cref="Refresh"/> once and every localized binding updates.
/// </summary>
public sealed class Strings : ObservableObject
{
    public static Strings Instance { get; } = new();

    private static string T(string key) => Localizer.Instance.Get(key);

    public void Refresh() => OnPropertyChanged(string.Empty);

    // navigation
    public string NavUpdate => T("nav_update");
    public string NavMonitor => T("nav_monitor");
    public string NavCells => T("nav_cells");
    public string NavConsole => T("nav_console");
    public string NavBms => T("nav_bms");

    // connection
    public string Connect => T("connect");
    public string Disconnect => T("disconnect");
    public string Language => T("language");

    // common buttons
    public string Browse => T("browse");
    public string Program => T("program");
    public string Send => T("send");
    public string Clear => T("clear");
    public string Start => T("start_monitoring");
    public string Stop => T("stop");
    public string ReadPack => T("read_pack");
    public string ReadBms => T("read_bms");

    // tiles
    public string TileSoc => T("tile_soc");
    public string TileState => T("tile_state");
    public string TilePower => T("tile_power");
    public string TileCurrent => T("tile_current");
    public string TileVoltage => T("tile_voltage");
    public string TileTemp => T("tile_temp");
    public string TilePacks => T("tile_packs");
    public string TileHealth => T("tile_health");
    public string TileCycles => T("tile_cycles");
    public string TileCapacity => T("tile_capacity");
    public string TileCellDelta => T("tile_celldelta");

    // headers / labels
    public string FirmwareFile => T("firmware_file");
    public string Update => T("update_info");
    public string ClearEeprom => T("clear_eeprom");
    public string ResumeLast => T("cancel_last_update");
    public string DeviceInfo => T("device_info");
    public string Log => T("log");
    public string PollInterval => T("poll_interval");
    public string BatteryPacks => T("battery_packs");
    public string LoggingJson => T("logging_json");
    public string RecordCsv => T("record_csv");
    public string Mqtt => T("mqtt");
    public string PublishMqtt => T("publish_mqtt");
    public string Pack => T("pack");
    public string Cells => T("cells_header");
    public string LimitsMgmt => T("limits_mgmt");

    // table column headers
    public string ColIndex => T("col_index");
    public string ColSoc => T("col_soc");
    public string ColVolt => T("col_volt");
    public string ColCurr => T("col_curr");
    public string ColTemp => T("col_temp");
    public string ColCellV => T("col_cellv");
    public string ColCell => T("col_cell");
    public string ColVoltage => T("col_voltage");
    public string ColTempShort => T("col_temp_short");
    public string ColCapacity => T("col_capacity");
    public string ColHealth => T("tile_health");

    // placeholders
    public string PhFirmware => T("ph_firmware");
    public string PhCommand => T("ph_command");
    public string PhServer => T("ph_server");
    public string PhPort => T("ph_port");
    public string PhTopic => T("ph_topic");

    // info bars / tags
    public string AlarmHeader => T("alarm_header");
    public string AlarmBody => T("alarm_body");
    public string NoCellHeader => T("nocell_header");
    public string NoCellBody => T("nocell_body");
    public string Rs485Header => T("rs485_header");
    public string Rs485Body => T("rs485_body");
    public string TagCharge => T("tag_charge");
    public string TagDischarge => T("tag_discharge");

    public string Trend => T("trend");
    public string ColTime => T("col_time");
    public string ViewChart => T("view_chart");
    public string ViewTable => T("view_table");
}
