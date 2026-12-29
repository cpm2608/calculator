using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CalculatorApp.Common
{
	public sealed class UpdateCheckResult
	{
		public bool IsSupported { get; set; } = true;
		public bool IsUpdateAvailable { get; set; }
		public string CurrentVersion { get; set; } = "";
		public string LatestTag { get; set; } = "";
		public string LatestVersion { get; set; } = "";
		public string PackageFormat { get; set; } = "";
		public string AssetName { get; set; } = "";
		public string DownloadUrl { get; set; } = "";
		public long AssetSizeBytes { get; set; }
		public string ReleaseUrl { get; set; } = GitHubUpdater.ReleasesPageUrl;
		public string ErrorMessage { get; set; }
	}

	public sealed class UpdateInstallResult
	{
		public bool Success { get; set; }
		public string Message { get; set; } = "";
	}

	public static class GitHubUpdater
	{
		public const string RepoOwner = "cpm2608";
		public const string RepoName = "calculator";
		public const string LatestReleaseApiUrl = "https://api.github.com/repos/cpm2608/calculator/releases/latest";
		public const string ReleasesPageUrl = "https://github.com/cpm2608/calculator/releases";

		private static readonly HttpClient s_httpClient = CreateHttpClient();

		private static HttpClient CreateHttpClient()
		{
			var client = new HttpClient
			{
				Timeout = TimeSpan.FromMinutes(5)
			};
			client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("uno-calculator-linux", "1.0"));
			client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
			return client;
		}

		public static string GetInstalledVersionString()
		{
			try
			{
				var versionFile = Path.Combine(AppContext.BaseDirectory, "VERSION");
				if (File.Exists(versionFile))
				{
					var text = File.ReadAllText(versionFile).Trim();
					if (!string.IsNullOrEmpty(text))
					{
						return text;
					}
				}
			}
			catch
			{
			}

			var asm = typeof(GitHubUpdater).Assembly;
			var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
			if (!string.IsNullOrWhiteSpace(info))
			{
				return info.Split('+')[0].Trim();
			}

			var ver = asm.GetName().Version;
			return ver != null ? $"{ver.Major}.{ver.Minor}.{Math.Max(ver.Build, 0)}" : "0.0.0";
		}

		public static async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
		{
			var currentRaw = GetInstalledVersionString();
			var currentVer = ParseVersion(currentRaw);

			if (!OperatingSystem.IsLinux())
			{
				return new UpdateCheckResult
				{
					IsSupported = false,
					CurrentVersion = currentRaw,
					ErrorMessage = "La actualización automática solo está disponible en Linux."
				};
			}

			try
			{
				using var response = await s_httpClient.GetAsync(LatestReleaseApiUrl, cancellationToken).ConfigureAwait(false);
				if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
				{
					return new UpdateCheckResult
					{
						CurrentVersion = currentRaw,
						ErrorMessage = "Aún no hay releases publicados en GitHub."
					};
				}

				response.EnsureSuccessStatusCode();
				var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
				using var doc = JsonDocument.Parse(json);
				var root = doc.RootElement;

				var tagName = root.TryGetProperty("tag_name", out var tagEl) ? (tagEl.GetString() ?? "") : "";
				var releaseUrl = root.TryGetProperty("html_url", out var urlEl) ? (urlEl.GetString() ?? ReleasesPageUrl) : ReleasesPageUrl;
				var latestVer = ParseVersion(tagName);
				var pkgFormat = DetectPackageFormat();
				var (debArch, rpmArch) = GetArchSuffixes();

				string assetName = "";
				string downloadUrl = "";
				long assetSize = 0;

				if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
				{
					foreach (var asset in assetsEl.EnumerateArray())
					{
						var name = asset.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? "") : "";
						var url = asset.TryGetProperty("browser_download_url", out var dEl) ? (dEl.GetString() ?? "") : "";
						var size = asset.TryGetProperty("size", out var sEl) && sEl.TryGetInt64(out var s) ? s : 0;

						if (pkgFormat == "deb" && name.EndsWith(".deb", StringComparison.OrdinalIgnoreCase) &&
							name.Contains(debArch, StringComparison.OrdinalIgnoreCase))
						{
							assetName = name;
							downloadUrl = url;
							assetSize = size;
							break;
						}

						if (pkgFormat == "rpm" && name.EndsWith(".rpm", StringComparison.OrdinalIgnoreCase) &&
							name.Contains(rpmArch, StringComparison.OrdinalIgnoreCase))
						{
							assetName = name;
							downloadUrl = url;
							assetSize = size;
							break;
						}
					}
				}

				var isNewer = latestVer != null && currentVer != null && latestVer > currentVer;
				return new UpdateCheckResult
				{
					CurrentVersion = currentRaw,
					LatestTag = tagName,
					LatestVersion = latestVer?.ToString() ?? tagName.TrimStart('v', 'V'),
					PackageFormat = pkgFormat,
					AssetName = assetName,
					DownloadUrl = downloadUrl,
					AssetSizeBytes = assetSize,
					ReleaseUrl = releaseUrl,
					IsUpdateAvailable = isNewer && !string.IsNullOrEmpty(downloadUrl),
					ErrorMessage = isNewer && string.IsNullOrEmpty(downloadUrl)
						? $"Se encontró {tagName}, pero no hay paquete .{pkgFormat} compatible para esta arquitectura."
						: null
				};
			}
			catch (Exception ex)
			{
				return new UpdateCheckResult
				{
					CurrentVersion = currentRaw,
					ErrorMessage = $"No se pudo comprobar actualizaciones: {ex.Message}"
				};
			}
		}

		public static async Task<UpdateInstallResult> DownloadAndInstallAsync(
			UpdateCheckResult updateInfo,
			Action<string, double?> reportProgress,
			CancellationToken cancellationToken = default)
		{
			if (!OperatingSystem.IsLinux())
			{
				return new UpdateInstallResult
				{
					Success = false,
					Message = "La instalación automática solo está disponible en Linux."
				};
			}

			if (updateInfo == null || string.IsNullOrWhiteSpace(updateInfo.DownloadUrl))
			{
				return new UpdateInstallResult
				{
					Success = false,
					Message = "No hay información válida de actualización."
				};
			}

			var ext = updateInfo.PackageFormat == "rpm" ? ".rpm" : ".deb";
			var tempFile = Path.Combine(Path.GetTempPath(), $"uno-calculator-update-{Guid.NewGuid():N}{ext}");

			try
			{
				reportProgress?.Invoke($"Descargando {updateInfo.AssetName}...", 0);

				using (var response = await s_httpClient.GetAsync(
					updateInfo.DownloadUrl,
					HttpCompletionOption.ResponseHeadersRead,
					cancellationToken).ConfigureAwait(false))
				{
					response.EnsureSuccessStatusCode();
					var totalBytes = response.Content.Headers.ContentLength ?? updateInfo.AssetSizeBytes;

					await using (var remoteStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
					await using (var localStream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
					{
						var buffer = new byte[81920];
						long totalRead = 0;
						int bytesRead;
						int lastReportedPercent = -1;

						while ((bytesRead = await remoteStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
						{
							await localStream.WriteAsync(buffer, 0, bytesRead, cancellationToken).ConfigureAwait(false);
							totalRead += bytesRead;

							if (totalBytes > 0)
							{
								var pct = Math.Min(100, (int)(totalRead * 100 / totalBytes));
								if (pct != lastReportedPercent)
								{
									lastReportedPercent = pct;
									reportProgress?.Invoke($"Descargando {updateInfo.AssetName} ({pct}%)...", pct);
								}
							}
						}
					}
				}

				if (!File.Exists(tempFile) || new FileInfo(tempFile).Length == 0)
				{
					return new UpdateInstallResult
					{
						Success = false,
						Message = "El archivo descargado está vacío."
					};
				}

				if (!CommandExists("pkexec"))
				{
					return new UpdateInstallResult
					{
						Success = false,
						Message = $"Paquete descargado en {tempFile}, pero no se encontró pkexec para instalarlo automáticamente."
					};
				}

				reportProgress?.Invoke("Instalando actualización (se solicitará contraseña)...", null);

				var installScript = ext == ".deb"
					? "if command -v apt-get >/dev/null 2>&1; then apt-get install -y --allow-downgrades \"$1\"; else dpkg -i \"$1\"; fi"
					: "if command -v dnf >/dev/null 2>&1; then dnf install -y \"$1\"; elif command -v zypper >/dev/null 2>&1; then zypper --non-interactive install -y \"$1\"; else rpm -Uvh --force \"$1\"; fi";

				var psi = new ProcessStartInfo
				{
					FileName = "pkexec",
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					CreateNoWindow = true
				};
				psi.ArgumentList.Add("/bin/sh");
				psi.ArgumentList.Add("-c");
				psi.ArgumentList.Add(installScript);
				psi.ArgumentList.Add("uno-calculator-updater");
				psi.ArgumentList.Add(tempFile);

				using var proc = Process.Start(psi);
				if (proc == null)
				{
					return new UpdateInstallResult
					{
						Success = false,
						Message = "No se pudo iniciar el proceso de instalación."
					};
				}

				var stdOutTask = proc.StandardOutput.ReadToEndAsync(cancellationToken);
				var stdErrTask = proc.StandardError.ReadToEndAsync(cancellationToken);
				await proc.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
				var stdOut = await stdOutTask.ConfigureAwait(false);
				var stdErr = await stdErrTask.ConfigureAwait(false);

				if (proc.ExitCode == 0)
				{
					return new UpdateInstallResult
					{
						Success = true,
						Message = $"Actualización {updateInfo.LatestTag} instalada correctamente. Reinicia la app para aplicar los cambios."
					};
				}

				if (proc.ExitCode == 126 || proc.ExitCode == 127)
				{
					return new UpdateInstallResult
					{
						Success = false,
						Message = "Instalación cancelada por el usuario o sin permisos."
					};
				}

				var detail = !string.IsNullOrWhiteSpace(stdErr) ? stdErr.Trim() : stdOut.Trim();
				if (detail.Length > 240)
				{
					detail = detail.Substring(0, 240) + "...";
				}

				return new UpdateInstallResult
				{
					Success = false,
					Message = $"Error al instalar ({proc.ExitCode}): {detail}"
				};
			}
			catch (OperationCanceledException)
			{
				return new UpdateInstallResult
				{
					Success = false,
					Message = "Actualización cancelada."
				};
			}
			catch (Exception ex)
			{
				return new UpdateInstallResult
				{
					Success = false,
					Message = $"Error durante la actualización: {ex.Message}"
				};
			}
			finally
			{
				try
				{
					if (File.Exists(tempFile))
					{
						File.Delete(tempFile);
					}
				}
				catch
				{
				}
			}
		}

		public static void RestartApplication()
		{
			var executable = File.Exists("/usr/bin/uno-calculator")
				? "/usr/bin/uno-calculator"
				: Environment.ProcessPath;

			if (!string.IsNullOrWhiteSpace(executable))
			{
				var psi = new ProcessStartInfo
				{
					FileName = "/bin/sh",
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardInput = false,
					RedirectStandardOutput = false,
					RedirectStandardError = false
				};
				psi.ArgumentList.Add("-c");
				psi.ArgumentList.Add("sleep 0.5 && exec \"$1\" >/dev/null 2>&1 </dev/null");
				psi.ArgumentList.Add("uno-calculator-restart");
				psi.ArgumentList.Add(executable);
				Process.Start(psi);
			}

			Environment.Exit(0);
		}

		private static Version ParseVersion(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return null;
			}

			var clean = raw.Trim().TrimStart('v', 'V');
			clean = clean.Split('+', ' ')[0];
			clean = clean.Split('-')[0];

			if (Version.TryParse(clean, out var parsed))
			{
				var build = parsed.Build < 0 ? 0 : parsed.Build;
				var revision = parsed.Revision < 0 ? 0 : parsed.Revision;
				return new Version(parsed.Major, parsed.Minor, build, revision);
			}

			return null;
		}

		private static (string debArch, string rpmArch) GetArchSuffixes()
		{
			return RuntimeInformation.OSArchitecture switch
			{
				Architecture.Arm64 => ("arm64", "aarch64"),
				_ => ("amd64", "x86_64")
			};
		}

		private static string DetectPackageFormat()
		{
			if (RunExitCode("dpkg", "-s", "uno-calculator") == 0)
			{
				return "deb";
			}

			if (RunExitCode("rpm", "-q", "uno-calculator") == 0)
			{
				return "rpm";
			}

			try
			{
				if (File.Exists("/etc/os-release"))
				{
					var text = File.ReadAllText("/etc/os-release").ToLowerInvariant();
					if (text.Contains("fedora") || text.Contains("rhel") || text.Contains("centos") || text.Contains("suse") || text.Contains("nobara"))
					{
						return "rpm";
					}
					if (text.Contains("debian") || text.Contains("ubuntu") || text.Contains("mint") || text.Contains("pop"))
					{
						return "deb";
					}
				}
			}
			catch
			{
			}

			return CommandExists("rpm") && !CommandExists("dpkg") ? "rpm" : "deb";
		}

		private static bool CommandExists(string command)
		{
			return RunExitCode("/bin/sh", "-c", $"command -v '{command}' >/dev/null 2>&1") == 0;
		}

		private static int RunExitCode(string fileName, params string[] args)
		{
			try
			{
				var psi = new ProcessStartInfo
				{
					FileName = fileName,
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					CreateNoWindow = true
				};
				foreach (var arg in args)
				{
					psi.ArgumentList.Add(arg);
				}

				using var proc = Process.Start(psi);
				if (proc == null)
				{
					return -1;
				}
				proc.WaitForExit(3000);
				return proc.HasExited ? proc.ExitCode : -1;
			}
			catch
			{
				return -1;
			}
		}
	}
}
