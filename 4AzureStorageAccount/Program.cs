using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

class Program
{
    static async Task Main(string[] args)
    {
        string connectionString = "CONNECTION_STRING";
        string containerName = "backups";

        string baseBackupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local_backups");
        string currentDate = DateTime.Now.ToString("yyyy-MM-dd");
        string targetBackupFolderName = $"backup_{currentDate}";
        string targetBackupFolderPath = Path.Combine(baseBackupDir, targetBackupFolderName);

        Console.WriteLine("[Info] Создание локальной директории для бекапа...");
        if (!Directory.Exists(targetBackupFolderPath))
        {
            Directory.CreateDirectory(targetBackupFolderPath);
            Console.WriteLine($"[Успех] Папка создана: {targetBackupFolderPath}");
        }
        else
        {
            Console.WriteLine("[Инфо] Папка уже существует.");
        }

        Console.WriteLine("[Info] Генерация дампов баз данных...");
        string[] databases = { "production_db", "analytics_db", "users_auth_db" };
        var random = new Random();

        foreach (string db in databases)
        {
            string fileName = $"{db}__{currentDate}.sql";
            string filePath = Path.Combine(targetBackupFolderPath, fileName);

            string fakeDumpContent = $@"
                -- Fake SQL Database Dump for {db}
                -- Generated: {DateTime.Now}
                -- Database Size: {random.Next(100, 1000)} MB
                FORCE LOGOUT USERS;
                BACKUP DATABASE [{db}] TO DISK = N'/var/backups/{fileName}';
            ";

            await File.WriteAllTextAsync(filePath, fakeDumpContent, Encoding.UTF8);
            Console.WriteLine($" -> Сгенерирован файл: {fileName}");
        }
        Console.WriteLine("[Azure] Подключение к облаку и загрузка файлов...");

        try
        {
            BlobServiceClient blobServiceClient = new BlobServiceClient(connectionString);
            BlobContainerClient containerClient = blobServiceClient.GetBlobContainerClient(containerName);

            await containerClient.CreateIfNotExistsAsync();

            string[] generatedFiles = Directory.GetFiles(targetBackupFolderPath);

            foreach (string filePath in generatedFiles)
            {
                string fileName = Path.GetFileName(filePath);
                string blobName = $"{targetBackupFolderName}/{fileName}";

                BlobClient blobClient = containerClient.GetBlobClient(blobName);

                Console.WriteLine($"[Загрузка] Накатываем файл: {fileName} -> {blobName}");

                using (FileStream uploadFileStream = File.OpenRead(filePath))
                {
                    await blobClient.UploadAsync(uploadFileStream, new BlobUploadOptions
                    {
                        HttpHeaders = new BlobHttpHeaders { ContentType = "application/octet-stream" }
                    });
                }
            }

            Console.WriteLine("[Успех] Все файлы дампов успешно отправлены в Azure Storage!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Ошибка] Не удалось выполнить операцию: {ex.Message}");
        }

        Console.ResetColor();
    }
}