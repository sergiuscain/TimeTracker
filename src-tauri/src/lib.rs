use serde::Serialize;
use serde_json::{json, Map, Value};
use std::{
    fs,
    path::{Path, PathBuf},
    sync::Mutex,
    time::SystemTime,
};
use tauri::{
    menu::{Menu, MenuItem},
    tray::{MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent},
    AppHandle, Emitter, Manager,
};
use tauri_plugin_autostart::MacosLauncher;
#[cfg(windows)]
use tauri_plugin_notification::NotificationExt;
use tauri_plugin_shell::ShellExt;

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct AppSettings {
    connection_string: String,
    grace_period_seconds: u32,
    min_active_session_duration_seconds: u32,
    browser_fallback: bool,
    journal_untracked_domains: bool,
    launch_at_startup: bool,
    theme: Option<String>,
    close_behavior: Option<String>,
}

fn config_path() -> Result<PathBuf, String> {
    let app_data = std::env::var_os("APPDATA")
        .map(PathBuf::from)
        .ok_or_else(|| "APPDATA is not available".to_string())?;
    let directory = app_data.join("TimeTracker");
    fs::create_dir_all(&directory)
        .map_err(|error| format!("Failed to create {}: {error}", directory.display()))?;
    Ok(directory.join("config.json"))
}

fn read_config(path: &Path) -> Result<Value, String> {
    let config = match fs::read_to_string(path) {
        Ok(contents) => serde_json::from_str(&contents)
            .map_err(|error| format!("Failed to parse {}: {error}", path.display()))?,
        Err(error) if error.kind() == std::io::ErrorKind::NotFound => json!({
            "ConnectionStrings": {
                "Default": "Data Source=timetracker.db"
            },
            "TimeTracker": {
                "GracePeriodSeconds": 30,
                "MinActiveSessionDurationSeconds": 10
            },
            "Application": {
                "LaunchAtStartup": false,
                "Theme": "slate",
                "CloseBehavior": null
            }
        }),
        Err(error) => return Err(format!("Failed to read {}: {error}", path.display())),
    };

    if !config.is_object() {
        return Err("The TimeTracker config must contain a JSON object.".to_string());
    }

    Ok(config)
}

fn config_settings(config: &Value) -> AppSettings {
    let number = |path: &str, fallback: u32| {
        config
            .pointer(path)
            .and_then(Value::as_u64)
            .and_then(|value| u32::try_from(value).ok())
            .unwrap_or(fallback)
    };

    let close_behavior = config
        .pointer("/Application/CloseBehavior")
        .and_then(Value::as_str)
        .filter(|value| matches!(*value, "minimizeToTray" | "exit"))
        .map(str::to_owned);

    AppSettings {
        connection_string: config
            .pointer("/ConnectionStrings/Default")
            .and_then(Value::as_str)
            .unwrap_or("Data Source=timetracker.db")
            .to_owned(),
        grace_period_seconds: number("/TimeTracker/GracePeriodSeconds", 30),
        min_active_session_duration_seconds: number(
            "/TimeTracker/MinActiveSessionDurationSeconds",
            10,
        ),
        browser_fallback: config
            .pointer("/TimeTracker/BrowserFallback")
            .and_then(Value::as_bool)
            .unwrap_or(false),
        journal_untracked_domains: config
            .pointer("/TimeTracker/JournalUntrackedDomains")
            .and_then(Value::as_bool)
            .unwrap_or(false),
        launch_at_startup: config
            .pointer("/Application/LaunchAtStartup")
            .and_then(Value::as_bool)
            .unwrap_or(false),
        theme: config
            .pointer("/Application/Theme")
            .and_then(Value::as_str)
            .map(str::to_owned),
        close_behavior,
    }
}

fn set_config_value(
    config: &mut Value,
    section_name: &str,
    key: &str,
    value: Value,
) -> Result<(), String> {
    let root = config
        .as_object_mut()
        .ok_or_else(|| "The TimeTracker config must contain a JSON object.".to_string())?;
    let section = root
        .entry(section_name)
        .or_insert_with(|| Value::Object(Map::new()))
        .as_object_mut()
        .ok_or_else(|| format!("The {section_name} config section must be an object."))?;
    section.insert(key.to_string(), value);
    Ok(())
}

fn write_config(path: &Path, config: &Value) -> Result<(), String> {
    let nonce = SystemTime::now()
        .duration_since(SystemTime::UNIX_EPOCH)
        .map_err(|error| format!("System clock error: {error}"))?
        .as_nanos();
    let temporary_path = PathBuf::from(format!("{}.{}.tmp", path.display(), nonce));
    let backup_path = PathBuf::from(format!("{}.{}.bak", path.display(), nonce));
    let contents = serde_json::to_vec_pretty(config)
        .map_err(|error| format!("Failed to serialize settings: {error}"))?;

    fs::write(&temporary_path, contents)
        .map_err(|error| format!("Failed to write {}: {error}", temporary_path.display()))?;

    match fs::rename(&temporary_path, path) {
        Ok(()) => Ok(()),
        Err(rename_error) if path.exists() => {
            fs::rename(path, &backup_path).map_err(|error| {
                let _ = fs::remove_file(&temporary_path);
                format!("Failed to replace {}: {error}", path.display())
            })?;

            match fs::rename(&temporary_path, path) {
                Ok(()) => {
                    if let Err(error) = fs::remove_file(&backup_path) {
                        log::warn!(
                            "Settings were saved, but backup cleanup failed for {}: {error}",
                            backup_path.display()
                        );
                    }
                    Ok(())
                }
                Err(error) => {
                    let _ = fs::rename(&backup_path, path);
                    let _ = fs::remove_file(&temporary_path);
                    Err(format!(
                        "Failed to replace {}: {error}; initial rename error: {rename_error}",
                        path.display()
                    ))
                }
            }
        }
        Err(error) => {
            let _ = fs::remove_file(&temporary_path);
            Err(format!("Failed to write {}: {error}", path.display()))
        }
    }
}

#[tauri::command]
fn get_app_settings() -> Result<AppSettings, String> {
    Ok(config_settings(&read_config(&config_path()?)?))
}

static SETTINGS_WRITE_LOCK: Mutex<()> = Mutex::new(());

#[tauri::command]
fn save_app_settings(settings: Map<String, Value>) -> Result<AppSettings, String> {
    let _guard = SETTINGS_WRITE_LOCK
        .lock()
        .map_err(|error| error.to_string())?;
    save_config_settings(&config_path()?, settings)
}

fn save_config_settings(path: &Path, settings: Map<String, Value>) -> Result<AppSettings, String> {
    let mut config = read_config(path)?;
    for (name, mut value) in settings {
        let (section, key) = match name.as_str() {
            "connectionString" => {
                let connection = value.as_str().unwrap_or_default();
                if connection.trim().is_empty() || connection.len() > 1024 {
                    return Err("Укажите допустимую строку подключения к базе данных.".to_string());
                }
                value = json!(connection.trim());
                ("ConnectionStrings", "Default")
            }
            "gracePeriodSeconds" | "minActiveSessionDurationSeconds" => {
                if !value.as_u64().is_some_and(|seconds| seconds <= 3600) {
                    return Err("Некорректная длительность в настройках приложения.".to_string());
                }
                let key = if name == "gracePeriodSeconds" {
                    "GracePeriodSeconds"
                } else {
                    "MinActiveSessionDurationSeconds"
                };
                ("TimeTracker", key)
            }
            "browserFallback" if value.is_boolean() => ("TimeTracker", "BrowserFallback"),
            "journalUntrackedDomains" if value.is_boolean() => {
                ("TimeTracker", "JournalUntrackedDomains")
            }
            "launchAtStartup" if value.is_boolean() => ("Application", "LaunchAtStartup"),
            "theme" => {
                if !matches!(
                    value.as_str(),
                    Some("graphite" | "aurora" | "amethyst" | "classic" | "slate")
                ) {
                    return Err("Выбрана неизвестная тема оформления.".to_string());
                }
                ("Application", "Theme")
            }
            "closeBehavior" => {
                if !value.is_null() && !matches!(value.as_str(), Some("minimizeToTray" | "exit")) {
                    return Err("Выбран неизвестный вариант закрытия приложения.".to_string());
                }
                ("Application", "CloseBehavior")
            }
            _ => return Err(format!("Некорректное значение настройки: {name}")),
        };
        set_config_value(&mut config, section, key, value)?;
    }
    write_config(path, &config)?;
    Ok(config_settings(&config))
}

fn read_close_behavior() -> Result<Option<String>, String> {
    let config_path = config_path()?;
    let contents = match fs::read_to_string(&config_path) {
        Ok(contents) => contents,
        Err(error) if error.kind() == std::io::ErrorKind::NotFound => return Ok(None),
        Err(error) => return Err(format!("Failed to read {}: {error}", config_path.display())),
    };
    let config: serde_json::Value = serde_json::from_str(&contents)
        .map_err(|error| format!("Failed to parse {}: {error}", config_path.display()))?;

    Ok(config
        .pointer("/Application/CloseBehavior")
        .and_then(serde_json::Value::as_str)
        .map(str::to_owned))
}

fn stop_backend_and_exit(app: &AppHandle) {
    if let Some(pid) = app.try_state::<u32>() {
        let pid = *pid;
        if let Err(error) = std::process::Command::new("taskkill")
            .args(["/PID", &pid.to_string(), "/F"])
            .spawn()
        {
            log::error!("Failed to stop backend process {pid}: {error}");
        }
    }

    app.exit(0);
}

#[tauri::command]
fn exit_app(app: AppHandle) {
    stop_backend_and_exit(&app);
}

#[tauri::command]
fn hide_main_window(window: tauri::WebviewWindow) -> Result<(), String> {
    window.hide().map_err(|error| error.to_string())
}

fn show_main_window(app: &AppHandle) {
    let Some(window) = app.get_webview_window("main") else {
        log::error!("The main window is unavailable.");
        return;
    };

    if let Err(error) = window.unminimize() {
        log::error!("Failed to restore the main window: {error}");
    }
    if let Err(error) = window.show() {
        log::error!("Failed to show the main window: {error}");
    }
    if let Err(error) = window.set_focus() {
        log::error!("Failed to focus the main window: {error}");
    }
}

#[cfg(any(windows, test))]
fn discovered_application(line: &[u8]) -> Option<String> {
    let payload = line.strip_prefix(b"TIMETRACKER_NEW_APPLICATION ")?;
    let name: String = serde_json::from_slice(payload).ok()?;
    if name.trim().is_empty() {
        return None;
    }
    Some(name)
}

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let builder = tauri::Builder::default();
    #[cfg(windows)]
    let builder = builder.plugin(tauri_plugin_notification::init());

    builder
        .invoke_handler(tauri::generate_handler![
            exit_app,
            hide_main_window,
            get_app_settings,
            save_app_settings
        ])
        .plugin(tauri_plugin_single_instance::init(|app, _args, _cwd| {
            show_main_window(app)
        }))
        .plugin(tauri_plugin_shell::init())
        .plugin(tauri_plugin_autostart::init(
            MacosLauncher::LaunchAgent,
            Some(vec![]),
        ))
        .setup(|app| {
            #[cfg(windows)]
            let desktop = {
                let app_handle = app.handle().clone();
                let activation_handle = app_handle.clone();
                app.notification().on_action(move |action| {
                    if action.action_id() == "tap" {
                        show_main_window(&activation_handle);
                    }
                })?;
                app_handle
            };

            // Запускаем .NET бэкенд
            let sidecar = app
                .shell()
                .sidecar("timetracker-api")
                .expect("failed to create sidecar command")
                .args(["--urls", "http://127.0.0.1:5000"]);

            let (mut rx, child) = sidecar.spawn().expect("Failed to spawn sidecar");
            let backend_pid = child.pid();
            app.manage(backend_pid);

            tauri::async_runtime::spawn(async move {
                while let Some(event) = rx.recv().await {
                    match event {
                        tauri_plugin_shell::process::CommandEvent::Stdout(line) => {
                            #[cfg(windows)]
                            if let Some(name) = discovered_application(&line) {
                                if let Err(error) = desktop
                                    .notification()
                                    .builder()
                                    .title(format!("Новое приложение · {name}"))
                                    .body("Откройте TimeTracker, чтобы выбрать группу или отказаться от отслеживания.")
                                    .sound("Default")
                                    .show()
                                {
                                    log::warn!("Failed to prepare the new application notification: {error}");
                                }
                                continue;
                            }
                            println!("[Backend] {}", String::from_utf8_lossy(&line));
                        }
                        tauri_plugin_shell::process::CommandEvent::Stderr(line) => {
                            eprintln!("[Backend ERR] {}", String::from_utf8_lossy(&line));
                        }
                        _ => {}
                    }
                }
            });

            // Меню трея
            let show = MenuItem::with_id(app, "show", "Показать окно", true, None::<&str>)?;
            let quit = MenuItem::with_id(app, "quit", "Выйти", true, None::<&str>)?;
            let menu = Menu::with_items(app, &[&show, &quit])?;

            TrayIconBuilder::new()
                .icon(app.default_window_icon().unwrap().clone())
                .menu(&menu)
                .show_menu_on_left_click(false)
                .on_menu_event(move |app, event| match event.id().as_ref() {
                    "show" => show_main_window(app),
                    "quit" => {
                        stop_backend_and_exit(app);
                    }
                    _ => {}
                })
                .on_tray_icon_event(|tray, event| {
                    if let TrayIconEvent::Click {
                        button: MouseButton::Left,
                        button_state: MouseButtonState::Up,
                        ..
                    } = event
                    {
                        let app = tray.app_handle();
                        show_main_window(app);
                    }
                })
                .build(app)?;

            Ok(())
        })
        .on_window_event(|window, event| {
            if let tauri::WindowEvent::CloseRequested { api, .. } = event {
                api.prevent_close();
                match read_close_behavior() {
                    Ok(Some(value)) if value == "minimizeToTray" => {
                        if let Err(error) = window.hide() {
                            log::error!("Failed to hide the window to tray: {error}");
                        }
                    }
                    Ok(Some(value)) if value == "exit" => {
                        stop_backend_and_exit(&window.app_handle())
                    }
                    Ok(Some(value)) => {
                        log::warn!("Unknown close behavior in config: {value}");
                        if let Err(error) = window.emit("window-close-requested", ()) {
                            log::error!("Failed to request close behavior from frontend: {error}");
                        }
                    }
                    Ok(None) => {
                        if let Err(error) = window.emit("window-close-requested", ()) {
                            log::error!("Failed to request close behavior from frontend: {error}");
                        }
                    }
                    Err(error) => {
                        log::error!("{error}");
                        if let Err(emit_error) = window.emit("window-close-requested", ()) {
                            log::error!(
                                "Failed to request close behavior from frontend: {emit_error}"
                            );
                        }
                    }
                }
            }
        })
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn reads_only_application_discovery_events() {
        assert_eq!(
            discovered_application(b"TIMETRACKER_NEW_APPLICATION \"\\u0418\\u0433\\u0440\\u0430 & Co\"\r\n")
                .as_deref(),
            Some("Игра & Co")
        );
        assert_eq!(discovered_application(b"Server started"), None);
        assert_eq!(discovered_application(b"TIMETRACKER_NEW_APPLICATION null"), None);
        assert_eq!(discovered_application(b"TIMETRACKER_NEW_APPLICATION \" \""), None);
    }

    #[test]
    fn remembering_tray_preserves_an_external_domain_journal_opt_out() {
        let nonce = SystemTime::now()
            .duration_since(SystemTime::UNIX_EPOCH)
            .unwrap()
            .as_nanos();
        let directory = std::env::temp_dir().join(format!("timetracker-settings-{nonce}"));
        fs::create_dir_all(&directory).unwrap();
        let path = directory.join("config.json");
        let mut config = json!({
            "TimeTracker": { "JournalUntrackedDomains": true, "BrowserFallback": true },
            "Application": { "Theme": "aurora", "LaunchAtStartup": false },
            "Other": { "Keep": true }
        });
        write_config(&path, &config).unwrap();
        let cached = config_settings(&read_config(&path).unwrap());
        assert!(cached.journal_untracked_domains);

        config["TimeTracker"]["JournalUntrackedDomains"] = json!(false);
        write_config(&path, &config).unwrap();

        let tray = save_config_settings(
            &path,
            Map::from_iter([("closeBehavior".to_owned(), json!("minimizeToTray"))]),
        )
        .unwrap();
        assert!(!tray.journal_untracked_domains);
        assert_eq!(tray.close_behavior.as_deref(), Some("minimizeToTray"));
        config["Application"]["CloseBehavior"] = json!("minimizeToTray");
        assert_eq!(read_config(&path).unwrap(), config);

        let preferences = save_config_settings(
            &path,
            Map::from_iter([
                ("launchAtStartup".to_owned(), json!(true)),
                ("closeBehavior".to_owned(), Value::Null),
            ]),
        )
        .unwrap();
        assert!(!preferences.journal_untracked_domains);
        assert!(preferences.launch_at_startup);
        assert_eq!(preferences.close_behavior, None);
        config["Application"]["LaunchAtStartup"] = json!(true);
        config["Application"]["CloseBehavior"] = Value::Null;
        assert_eq!(read_config(&path).unwrap(), config);

        fs::remove_dir_all(directory).unwrap();
    }
}
