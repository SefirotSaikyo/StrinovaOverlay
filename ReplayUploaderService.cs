using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace StrinovaOverlay
{
    public class ReplayUploaderService : IDisposable
    {
        private readonly UserSettings _settings;
        private FileSystemWatcher _watcher;
        private HttpClient _httpClient;
        private bool _isUploading = false;
        private bool _isLoggedIn = false;

        public event Action<string> OnLog;

        public ReplayUploaderService(UserSettings settings)
        {
            _settings = settings;
            // Создаём HttpClient с поддержкой кук
            var handler = new HttpClientHandler
            {
                CookieContainer = new CookieContainer(),
                UseCookies = true,
                AllowAutoRedirect = false
            };
            _httpClient = new HttpClient(handler);
            _httpClient.Timeout = TimeSpan.FromMinutes(30);
        }

        /// <summary>
        /// Выполняет вход на сервер Zipline и сохраняет сессионные куки.
        /// </summary>
        public async Task<bool> TryLoginAsync()
        {
            if (string.IsNullOrWhiteSpace(_settings.ZiplineUrl) ||
                string.IsNullOrWhiteSpace(_settings.ZiplineUsername) ||
                string.IsNullOrWhiteSpace(_settings.ZiplinePassword))
            {
                Log("❌ Не заданы URL, логин или пароль для входа.");
                return false;
            }

            try
            {
                var loginPayload = new { username = _settings.ZiplineUsername, password = _settings.ZiplinePassword };
                var content = new StringContent(
                    Newtonsoft.Json.JsonConvert.SerializeObject(loginPayload),
                    Encoding.UTF8,
                    "application/json");

                var requestUrl = _settings.ZiplineUrl.TrimEnd('/') + "/api/auth/login";
                HttpResponseMessage response = await _httpClient.PostAsync(requestUrl, content);
                string responseBody = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    _isLoggedIn = true;
                    Log("✅ Успешный вход, сессия сохранена.");
                    return true;
                }
                else
                {
                    Log($"❌ Ошибка входа: {response.StatusCode} - {responseBody}");
                    _isLoggedIn = false;
                    return false;
                }
            }
            catch (Exception ex)
            {
                Log($"💥 Исключение при входе: {ex.Message}");
                _isLoggedIn = false;
                return false;
            }
        }

        public void Start()
        {
            if (string.IsNullOrWhiteSpace(_settings.ReplayFolderPath) ||
                !Directory.Exists(_settings.ReplayFolderPath))
            {
                Log("❌ Папка с реплеями не найдена.");
                return;
            }

            // При старте сразу пробуем войти, если выбран сессионный тип
            if (_settings.ZiplineAuthType == "Session")
            {
                _ = TryLoginAsync();
            }

            _watcher = new FileSystemWatcher(_settings.ReplayFolderPath)
            {
                Filter = "*.replay",
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
                EnableRaisingEvents = true
            };

            _watcher.Created += OnNewFileDetected;
            _watcher.Changed += OnNewFileDetected;
            Log($"✅ Сервис следит за папкой: {_settings.ReplayFolderPath}");
        }

        private async void OnNewFileDetected(object sender, FileSystemEventArgs e)
        {
            await Task.Delay(5000); // ждём, пока игра допишет файл
            await UploadFileAsync(e.FullPath);
        }

        public async Task<bool> UploadFileAsync(string filePath, int retryCount = 3)
        {
            if (_isUploading)
            {
                Log($"⏳ Пропускаем {Path.GetFileName(filePath)} – уже идёт загрузка");
                return false;
            }
            if (!File.Exists(filePath)) return false;

            _isUploading = true;
            string fileName = Path.GetFileName(filePath);

            try
            {
                if (_settings.UploadedReplays.Contains(fileName))
                {
                    Log($"⏭ {fileName} уже загружен ранее, пропускаем.");
                    return false;
                }

                // Если сессия не активна – пробуем войти
                if (!_isLoggedIn && _settings.ZiplineAuthType == "Session")
                {
                    Log("🔐 Сессия отсутствует, выполняем вход...");
                    if (!await TryLoginAsync())
                    {
                        Log("❌ Вход не удался, загрузка отменена.");
                        return false;
                    }
                }

                Log($"📤 Загружаем: {fileName}...");

                // Чтение файла с защитой от блокировок
                byte[] fileBytes = null;
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            using (var ms = new MemoryStream())
                            {
                                await fs.CopyToAsync(ms);
                                fileBytes = ms.ToArray();
                            }
                        }
                        break;
                    }
                    catch (IOException) when (attempt < 4)
                    {
                        Log($"⚠ Файл занят, попытка {attempt + 2} через 3 сек...");
                        await Task.Delay(3000);
                    }
                }

                if (fileBytes == null)
                {
                    Log($"💥 Не удалось прочитать файл {fileName}.");
                    return false;
                }

                // Отправка с повторами при ошибках
                for (int retry = 0; retry <= retryCount; retry++)
                {
                    try
                    {
                        using (var form = new MultipartFormDataContent())
                        {
                            var fileContent = new ByteArrayContent(fileBytes);
                            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
                            form.Add(fileContent, "file", fileName);

                            // Для сессионного типа НЕ добавляем другие заголовки – куки пойдут автоматически
                            Log("🔑 Авторизация: сессионные куки");

                            var requestUrl = _settings.ZiplineUrl.TrimEnd('/') + "/api/upload";
                            HttpResponseMessage response = await _httpClient.PostAsync(requestUrl, form);

                            if (response.IsSuccessStatusCode)
                            {
                                _settings.UploadedReplays.Add(fileName);
                                SaveUploadedList();
                                Log($"✅ {fileName} загружен успешно.");
                                return true;
                            }
                            else if (response.StatusCode == HttpStatusCode.Unauthorized)
                            {
                                string error = await response.Content.ReadAsStringAsync();
                                Log($"❌ Ошибка 401: {error}");

                                if (_settings.ZiplineAuthType == "Session")
                                {
                                    Log("🔄 Сессия истекла, пробуем войти заново...");
                                    if (await TryLoginAsync())
                                    {
                                        Log("🔁 Вход выполнен, повторяем загрузку.");
                                        continue; // повторяем попытку загрузки
                                    }
                                    else
                                    {
                                        Log("❌ Повторный вход не удался.");
                                        return false;
                                    }
                                }
                                else
                                {
                                    Log("⚠ Авторизация не прошла. Проверьте ключ/токен.");
                                    return false;
                                }
                            }
                            else
                            {
                                string error = await response.Content.ReadAsStringAsync();
                                Log($"❌ Ошибка {response.StatusCode}: {error}");
                                if (retry < retryCount)
                                {
                                    Log($"🔄 Повторная попытка {retry + 1} через 5 сек...");
                                    await Task.Delay(5000);
                                }
                            }
                        }
                    }
                    catch (Exception ex) when (retry < retryCount)
                    {
                        Log($"⚠ Ошибка сети (попытка {retry + 1}): {ex.Message}. Повтор через 5 сек...");
                        await Task.Delay(5000);
                    }
                }

                Log($"💥 Не удалось загрузить {fileName} после {retryCount + 1} попыток.");
                return false;
            }
            catch (Exception ex)
            {
                Log($"💥 Критическое исключение: {ex.Message}");
                return false;
            }
            finally
            {
                _isUploading = false;
            }
        }

        public async Task UploadExistingFiles()
        {
            if (!Directory.Exists(_settings.ReplayFolderPath))
            {
                Log("❌ Папка не существует.");
                return;
            }
            var files = Directory.GetFiles(_settings.ReplayFolderPath, "*.replay");
            Log($"🔍 Найдено реплеев: {files.Length}. Начинаем проверку...");
            foreach (var file in files)
            {
                if (!_settings.UploadedReplays.Contains(Path.GetFileName(file)))
                {
                    await UploadFileAsync(file);
                    await Task.Delay(500);
                }
            }
            Log("🏁 Загрузка существующих реплеев завершена.");
        }

        public void Stop()
        {
            _watcher?.Dispose();
            _watcher = null;
            Log("Сервис остановлен.");
        }

        public void Dispose()
        {
            Stop();
            _httpClient?.Dispose();
        }

        private void SaveUploadedList()
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "stats.json");
                string json = Newtonsoft.Json.JsonConvert.SerializeObject(_settings, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(path, json);
            }
            catch { }
        }

        private void Log(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ReplayUploader] {DateTime.Now:T} - {message}");
            OnLog?.Invoke($"{DateTime.Now:T} {message}");
        }
    }
}