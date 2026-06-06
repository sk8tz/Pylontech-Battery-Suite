using System.Text.Json;

namespace PylonUpdater.Core.Localization;

/// <summary>
/// Minimal multi-language string table (port of the original <c>MultiLanguages</c>).
/// Strings live in JSON dictionaries; <see cref="Current"/> selects the active language.
/// </summary>
public sealed class Localizer
{
    private readonly Dictionary<string, Dictionary<string, string>> _languages = new(StringComparer.OrdinalIgnoreCase);
    private string _current = "en";

    public static Localizer Instance { get; } = CreateDefault();

    public IReadOnlyCollection<string> Languages => _languages.Keys;

    public string Current
    {
        get => _current;
        set
        {
            if (_languages.ContainsKey(value))
            {
                _current = value;
                LanguageChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? LanguageChanged;

    public void AddLanguage(string code, Dictionary<string, string> entries) => _languages[code] = entries;

    /// <summary>Loads a <c>{ "en": {..}, "zh": {..} }</c> JSON table, merging into existing languages.</summary>
    public void LoadJson(string json)
    {
        var table = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json);
        if (table is null) return;
        foreach (var (lang, entries) in table)
            _languages[lang] = entries;
    }

    public string this[string key] => Get(key);

    public string Get(string key)
    {
        if (_languages.TryGetValue(_current, out var entries) && entries.TryGetValue(key, out var value))
            return value;
        if (_languages.TryGetValue("en", out var fallback) && fallback.TryGetValue(key, out var en))
            return en;
        return key;
    }

    private static Localizer CreateDefault()
    {
        var loc = new Localizer();
        loc.AddLanguage("en", new()
        {
            ["app_title"] = "Pylontech Battery Suite",
            ["connection"] = "Connection",
            ["serial_port"] = "Serial port",
            ["baud_rate"] = "Baud rate",
            ["connect"] = "Connect",
            ["disconnect"] = "Disconnect",
            ["firmware_file"] = "Firmware file",
            ["browse"] = "Browse…",
            ["update_info"] = "Update",
            ["clear_eeprom"] = "Clear EEPROM",
            ["immediate_update"] = "Immediate update",
            ["cancel_last_update"] = "Resume last update",
            ["program"] = "Program",
            ["retry"] = "Retry",
            ["complete"] = "Complete",
            ["packets"] = "Packets",
            ["check"] = "Check",
            ["log"] = "Log",
            ["device_info"] = "Device info",
            ["log_connected"] = "Connected.",
            ["log_disconnect"] = "Disconnected.",
            ["connect_timeout"] = "Connection timed out.",
            ["monitor_only"] = "Flashing is not available on this platform (monitor only).",
            ["language"] = "Language",
            // navigation
            ["nav_update"] = "Firmware update",
            ["nav_monitor"] = "Monitor",
            ["nav_cells"] = "Cells",
            ["nav_console"] = "Console",
            ["nav_bms"] = "BMS (RS485)",
            // buttons
            ["send"] = "Send",
            ["clear"] = "Clear",
            ["start_monitoring"] = "Start monitoring",
            ["stop"] = "Stop",
            ["read_pack"] = "Read pack",
            ["read_bms"] = "Read BMS",
            // tiles
            ["tile_soc"] = "State of charge",
            ["tile_state"] = "State",
            ["tile_power"] = "Power",
            ["tile_current"] = "Current",
            ["tile_voltage"] = "Avg voltage",
            ["tile_temp"] = "Temperature",
            ["tile_packs"] = "Packs",
            ["tile_health"] = "Health",
            ["tile_cycles"] = "Cycles",
            ["tile_capacity"] = "Capacity",
            ["tile_celldelta"] = "Cell delta",
            // headers / labels
            ["poll_interval"] = "Poll interval (s)",
            ["battery_packs"] = "Battery packs",
            ["logging_json"] = "Logging & JSON",
            ["record_csv"] = "Record time-series to CSV",
            ["mqtt"] = "MQTT",
            ["publish_mqtt"] = "Publish to MQTT",
            ["pack"] = "Pack",
            ["cells_header"] = "Cells",
            ["limits_mgmt"] = "Limits & management",
            // table columns
            ["col_index"] = "#",
            ["col_soc"] = "SOC",
            ["col_volt"] = "Volt (V)",
            ["col_curr"] = "Curr (A)",
            ["col_temp"] = "Temp (°C)",
            ["col_cellv"] = "Cell V lo/hi",
            ["col_cell"] = "Cell",
            ["col_voltage"] = "Voltage",
            ["col_temp_short"] = "Temp",
            ["col_capacity"] = "Capacity",
            // placeholders
            ["ph_firmware"] = ".bin or .zip",
            ["ph_command"] = "e.g. pwr, bat 1, soh, stat, info",
            ["ph_server"] = "server",
            ["ph_port"] = "port",
            ["ph_topic"] = "topic root",
            // info bars / tags
            ["alarm_header"] = "Battery alarm",
            ["alarm_body"] = "The battery stack reported a non-normal state.",
            ["nocell_header"] = "No cell data yet",
            ["nocell_body"] = "Connect to the battery and read a pack to see per-cell voltages and balance.",
            ["rs485_header"] = "RS485 protocol mode",
            ["rs485_body"] = "Set the link mode to 'Protocol' in the connection bar and connect to read BMS data (cells, cycles, capacity, limits).",
            ["tag_charge"] = "Charge",
            ["tag_discharge"] = "Discharge",
            ["trend"] = "Trend",
            ["col_time"] = "Time",
            ["view_chart"] = "Chart",
            ["view_table"] = "Table"
        });
        loc.AddLanguage("zh", new()
        {
            ["app_title"] = "Pylontech 电池套件",
            ["connection"] = "连接",
            ["serial_port"] = "串口",
            ["baud_rate"] = "波特率",
            ["connect"] = "连接",
            ["disconnect"] = "断开",
            ["firmware_file"] = "固件文件",
            ["browse"] = "浏览…",
            ["update_info"] = "升级",
            ["clear_eeprom"] = "清除 EEPROM",
            ["immediate_update"] = "立即升级",
            ["cancel_last_update"] = "续传上次升级",
            ["program"] = "升级",
            ["retry"] = "重试",
            ["complete"] = "完成",
            ["packets"] = "数据包",
            ["check"] = "校验",
            ["log"] = "日志",
            ["device_info"] = "设备信息",
            ["log_connected"] = "已连接。",
            ["log_disconnect"] = "已断开。",
            ["connect_timeout"] = "连接超时。",
            ["monitor_only"] = "当前平台不支持升级（仅监视）。",
            ["language"] = "语言",
            ["nav_update"] = "固件升级",
            ["nav_monitor"] = "监控",
            ["nav_cells"] = "电芯",
            ["nav_console"] = "控制台",
            ["nav_bms"] = "BMS (RS485)",
            ["send"] = "发送",
            ["clear"] = "清除",
            ["start_monitoring"] = "开始监控",
            ["stop"] = "停止",
            ["read_pack"] = "读取模组",
            ["read_bms"] = "读取 BMS",
            ["tile_soc"] = "荷电状态",
            ["tile_state"] = "状态",
            ["tile_power"] = "功率",
            ["tile_current"] = "电流",
            ["tile_voltage"] = "平均电压",
            ["tile_temp"] = "温度",
            ["tile_packs"] = "模组数",
            ["tile_health"] = "健康",
            ["tile_cycles"] = "循环次数",
            ["tile_capacity"] = "容量",
            ["tile_celldelta"] = "电芯压差",
            ["poll_interval"] = "轮询间隔(秒)",
            ["battery_packs"] = "电池模组",
            ["logging_json"] = "日志与 JSON",
            ["record_csv"] = "记录时间序列到 CSV",
            ["mqtt"] = "MQTT",
            ["publish_mqtt"] = "发布到 MQTT",
            ["pack"] = "模组",
            ["cells_header"] = "电芯",
            ["limits_mgmt"] = "限值与管理",
            ["col_index"] = "#",
            ["col_soc"] = "SOC",
            ["col_volt"] = "电压(V)",
            ["col_curr"] = "电流(A)",
            ["col_temp"] = "温度(°C)",
            ["col_cellv"] = "电芯电压 低/高",
            ["col_cell"] = "电芯",
            ["col_voltage"] = "电压",
            ["col_temp_short"] = "温度",
            ["col_capacity"] = "容量",
            ["ph_firmware"] = ".bin 或 .zip",
            ["ph_command"] = "例如 pwr, bat 1, soh, stat, info",
            ["ph_server"] = "服务器",
            ["ph_port"] = "端口",
            ["ph_topic"] = "主题前缀",
            ["alarm_header"] = "电池告警",
            ["alarm_body"] = "电池组报告了异常状态。",
            ["nocell_header"] = "暂无电芯数据",
            ["nocell_body"] = "连接电池并读取模组以查看每节电芯电压与均衡。",
            ["rs485_header"] = "RS485 协议模式",
            ["rs485_body"] = "在连接栏将链路模式设为 “Protocol” 并连接以读取 BMS 数据（电芯、循环、容量、限值）。",
            ["tag_charge"] = "充电",
            ["tag_discharge"] = "放电",
            ["trend"] = "趋势",
            ["col_time"] = "时间",
            ["view_chart"] = "图表",
            ["view_table"] = "表格"
        });
        return loc;
    }
}
