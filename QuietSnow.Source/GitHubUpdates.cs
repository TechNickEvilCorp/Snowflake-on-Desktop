using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WinterDesktop;

internal static class GitHubUpdates
{
	private const string Repo = "TechNickEvilCorp/Snowflake-on-Desktop";
	private const string AssetName = "QuietSnow-v2.exe";
	private const string StagePrefix = ".QuietSnowUpdate-";
	private const int ExecutableLimit = 24 * 1024 * 1024;
	private static readonly Regex TagPattern = new Regex(@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z");
	private static readonly Regex HashPattern = new Regex(@"\A[0-9a-fA-F]{64}\z");
	private static readonly HttpClient Client = CreateClient();

	[DataContract]
	internal sealed class Release
	{
		[DataMember(Name = "tag_name")] public string Tag { get; set; }
		[DataMember(Name = "assets")] public Asset[] Assets { get; set; }
		internal Version Version { get; set; }
		internal string Hash { get; set; }
	}

	[DataContract]
	internal sealed class Asset
	{
		[DataMember(Name = "name")] public string Name { get; set; }
		[DataMember(Name = "digest")] public string Digest { get; set; }
	}

	private static HttpClient CreateClient()
	{
		ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
		var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = ExecutableLimit };
		client.DefaultRequestHeaders.UserAgent.ParseAdd("QuietSnow-Windows");
		return client;
	}

	internal static async Task<Release> Find()
	{
		using (HttpResponseMessage response = await Client.GetAsync("https://api.github.com/repos/" + Repo + "/releases/latest").ConfigureAwait(false))
		{
			if (response.StatusCode == HttpStatusCode.NotFound)
				return null;
			response.EnsureSuccessStatusCode();
			using (Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
			{
				var release = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
				if (release == null || release.Tag == null || !TagPattern.IsMatch(release.Tag))
					throw new InvalidDataException("Тег релиза должен иметь формат v2.0.1.");

				release.Version = new Version(release.Tag.Substring(1) + ".0");
				if (release.Version <= Assembly.GetExecutingAssembly().GetName().Version)
					return null;

				Asset exe = Array.Find(release.Assets ?? new Asset[0], asset => asset != null && asset.Name == AssetName);
				const string digestPrefix = "sha256:";
				if (exe == null || exe.Digest == null || !exe.Digest.StartsWith(digestPrefix, StringComparison.Ordinal))
					throw new InvalidDataException("В новом релизе нет EXE с контрольной суммой GitHub.");
				release.Hash = exe.Digest.Substring(digestPrefix.Length);
				if (!HashPattern.IsMatch(release.Hash))
					throw new InvalidDataException("Некорректная контрольная сумма обновления.");
				return release;
			}
		}
	}

	internal static async Task<byte[]> Download(Release release)
	{
		string url = "https://github.com/" + Repo + "/releases/download/" + release.Tag + "/" + AssetName;
		using (HttpResponseMessage response = await Client.GetAsync(url).ConfigureAwait(false))
		{
			response.EnsureSuccessStatusCode();
			Uri origin = response.RequestMessage.RequestUri;
			if (origin.Scheme != Uri.UriSchemeHttps ||
				(origin.Host != "github.com" && origin.Host != "release-assets.githubusercontent.com" && origin.Host != "objects.githubusercontent.com"))
				throw new InvalidDataException("GitHub вернул неизвестный адрес загрузки.");
			byte[] data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
			using (var stream = new MemoryStream(data, false))
				VerifyHash(stream, release.Hash);
			return data;
		}
	}

	internal static void StartInstaller(Release release, byte[] data)
	{
		string target = Application.ExecutablePath;
		string directory = Path.Combine(Path.GetDirectoryName(target), StagePrefix + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(directory);
		try
		{
			string update = Path.Combine(directory, "update.exe");
			string worker = Path.Combine(directory, "worker.exe");
			File.WriteAllBytes(update, data);
			if (AssemblyName.GetAssemblyName(update).Version != release.Version)
				throw new InvalidDataException("Версия EXE отличается от тега релиза.");
			File.Copy(target, worker);
			using (Process current = Process.GetCurrentProcess())
			using (Process installer = Launch(worker, "--apply-update " + current.Id + " " + release.Hash + " \"" + Path.GetFileName(target) + "\""))
			{
			}
		}
		catch
		{
			RemoveStage(directory);
			throw;
		}
	}

	internal static void Apply(string[] args)
	{
		string worker = Application.ExecutablePath;
		string directory = Path.GetDirectoryName(worker);
		if (args.Length != 4 || !int.TryParse(args[1], out int parentId) || !HashPattern.IsMatch(args[2])
			|| !IsStage(directory) || Path.GetFileName(worker) != "worker.exe"
			|| args[3] != Path.GetFileName(args[3]) || !args[3].EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			return;

		string target = Path.Combine(Path.GetDirectoryName(directory), args[3]);
		string update = Path.Combine(directory, "update.exe");
		string backup = Path.Combine(directory, "backup.exe");
		bool targetVerified = false;
		bool replaced = false;
		try
		{
			using (var stream = File.OpenRead(update))
				VerifyHash(stream, args[2]);
			using (var current = File.OpenRead(target))
			using (var workerFile = File.OpenRead(worker))
				VerifyHash(current, ComputeHash(workerFile));
			targetVerified = true;
			Process parent;
			try
			{
				parent = Process.GetProcessById(parentId);
			}
			catch (ArgumentException)
			{
				parent = null;
			}
			using (parent)
			{
				if (parent != null && !parent.HasExited && !parent.WaitForExit(25000))
					throw new IOException("Старая версия всё ещё запущена.");
			}
			File.Replace(update, target, backup);
			replaced = true;
			using (Process app = Launch(target, ""))
			{
				if (app.WaitForExit(2500))
					throw new IOException("Обновлённое приложение завершилось при запуске.");
			}
		}
		catch (Exception error)
		{
			try
			{
				if (replaced)
					File.Replace(backup, target, null);
				if (targetVerified)
					using (Launch(target, "")) { }
			}
			catch (Exception)
			{
				MessageBox.Show("Не удалось запустить QuietSnow после обновления.\n" + error.Message, "Тихий снег");
				return;
			}
			MessageBox.Show("Обновление не установилось.\n" + error.Message, "Тихий снег");
			return;
		}
		try { File.Delete(backup); }
		catch (IOException) { }
		catch (UnauthorizedAccessException) { }
		finally
		{
			try { File.Delete(update); }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}
	}

	private static Process Launch(string exe, string args)
	{
		return Process.Start(new ProcessStartInfo(exe, args)
		{
			WorkingDirectory = Path.GetDirectoryName(exe),
			UseShellExecute = false,
			CreateNoWindow = true
		}) ?? throw new IOException("Не удалось запустить " + Path.GetFileName(exe) + ".");
	}

	private static void VerifyHash(Stream stream, string expected)
	{
		if (!string.Equals(ComputeHash(stream), expected, StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException("Контрольная сумма EXE не совпала.");
	}

	private static string ComputeHash(Stream stream)
	{
		using (SHA256 hash = SHA256.Create())
			return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
	}

	internal static void Cleanup()
	{
		try
		{
			string root = Path.GetDirectoryName(Application.ExecutablePath);
			foreach (string directory in Directory.EnumerateDirectories(root, StagePrefix + "*"))
			{
				if (IsStage(directory) && Directory.GetLastWriteTimeUtc(directory) < DateTime.UtcNow.AddDays(-1)
					&& !File.Exists(Path.Combine(directory, "backup.exe")))
					RemoveStage(directory);
			}
		}
		catch (IOException) { }
		catch (UnauthorizedAccessException) { }
	}

	private static bool IsStage(string directory)
	{
		string name = Path.GetFileName(directory);
		return name.StartsWith(StagePrefix, StringComparison.Ordinal)
			&& Guid.TryParseExact(name.Substring(StagePrefix.Length), "N", out _)
			&& (File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0;
	}

	private static void RemoveStage(string directory)
	{
		File.Delete(Path.Combine(directory, "update.exe"));
		File.Delete(Path.Combine(directory, "worker.exe"));
		Directory.Delete(directory);
	}
}
