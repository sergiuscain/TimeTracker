use tauri_plugin_shell::ShellExt;

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    tauri::Builder::default()
        .plugin(tauri_plugin_shell::init())
        .setup(|app| {
            // 1. Создаем команду для sidecar-бинарника
            let sidecar = app
                .shell()
                .sidecar("timetracker-api")
                .expect("failed to create sidecar command");

            // 2. Запускаем процесс
            let (mut rx, _child) = sidecar
                .spawn()
                .expect("Failed to spawn sidecar");

            // 3. Читаем вывод асинхронно в отдельной задаче
            tauri::async_runtime::spawn(async move {
                while let Some(event) = rx.recv().await {
                    match event {
                        tauri_plugin_shell::process::CommandEvent::Stdout(line) => {
                            println!("[Backend] {}", String::from_utf8_lossy(&line));
                        }
                        tauri_plugin_shell::process::CommandEvent::Stderr(line) => {
                            eprintln!("[Backend ERR] {}", String::from_utf8_lossy(&line));
                        }
                        _ => {}
                    }
                }
            });

            Ok(())
        })
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}