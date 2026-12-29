using System;
using System.Reflection;
using System.Threading.Tasks;
using CalculatorApp.Common;
using Windows.ApplicationModel;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace CalculatorApp
{
	public sealed partial class AboutFlyout : UserControl
	{
		private static UpdateCheckResult s_pendingUpdate;
		private static bool s_restartRequired;
		private static bool s_isBusy;
		private static string s_lastStatus = "Comprueba si hay una nueva versión en cpm2608/calculator.";

		public static event Action<string> RestartRequired;
		public static bool IsRestartRequired => s_restartRequired;

		public AboutFlyout()
		{
			this.InitializeComponent();
			PopulateStrings();
			SyncUpdateUi();
		}

		private void PopulateStrings()
		{
			var resourceLoader = Windows.ApplicationModel.Resources.ResourceLoader.GetForCurrentView();
			Header.Text = resourceLoader.GetString("AboutButton/Content");
			AboutNVControlCopyrightRun.Text = "© 2023 Uno Platform inc. All rights reserved.";
			AboutMSControlCopyrightRun.Text = resourceLoader.GetString("AboutControlCopyright")?.Replace("%1", "2019");

			AboutFlyoutVersion.Text = GetAppVersion();
		}

		private string GetAppVersion()
		{
			var installed = GitHubUpdater.GetInstalledVersionString();
			if (!string.IsNullOrWhiteSpace(installed) && installed != "0.0.0")
			{
				return $"Version {installed}";
			}

			var application = Application.Current;
			var assembly = application.GetType().GetTypeInfo().Assembly;

			if (assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>() is AssemblyInformationalVersionAttribute aiva)
			{
				return $"Version {aiva.InformationalVersion}";
			}
			else
			{
				var version = Package.Current.Id.Version;
				return $"Version {version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
			}
		}

		private void SyncUpdateUi()
		{
			UpdateStatusText.Text = s_lastStatus;
			UpdateActionButton.IsEnabled = !s_isBusy;

			if (s_restartRequired)
			{
				UpdateActionButton.Content = "Reiniciar app";
				UpdateProgressBar.Visibility = Visibility.Collapsed;
			}
			else if (s_pendingUpdate != null && s_pendingUpdate.IsUpdateAvailable)
			{
				UpdateActionButton.Content = "Descargar e instalar";
			}
			else
			{
				UpdateActionButton.Content = "Buscar actualizaciones";
			}
		}

		private async void OnUpdateActionButtonClick(object sender, RoutedEventArgs e)
		{
			if (s_isBusy)
			{
				return;
			}

			if (s_restartRequired)
			{
				GitHubUpdater.RestartApplication();
				return;
			}

			if (s_pendingUpdate != null && s_pendingUpdate.IsUpdateAvailable)
			{
				await DownloadAndInstallUpdateAsync();
			}
			else
			{
				await CheckForUpdatesAsync();
			}
		}

		public async Task CheckForUpdatesAsync()
		{
			if (s_isBusy || s_restartRequired)
			{
				SyncUpdateUi();
				return;
			}

			s_isBusy = true;
			s_pendingUpdate = null;
			s_lastStatus = "Buscando actualizaciones en GitHub...";
			UpdateStatusText.Text = s_lastStatus;
			UpdateActionButton.IsEnabled = false;
			UpdateActionButton.Content = "Comprobando...";
			UpdateProgressBar.IsIndeterminate = true;
			UpdateProgressBar.Visibility = Visibility.Visible;

			try
			{
				var result = await GitHubUpdater.CheckForUpdatesAsync();
				s_pendingUpdate = result;

				if (!string.IsNullOrEmpty(result.ErrorMessage))
				{
					s_lastStatus = result.ErrorMessage;
				}
				else if (result.IsUpdateAvailable)
				{
					var sizeMb = result.AssetSizeBytes > 0
						? $" ({result.AssetSizeBytes / (1024.0 * 1024.0):F1} MB)"
						: "";
					s_lastStatus = $"Nueva versión disponible: {result.LatestTag} (actual: {result.CurrentVersion}). Paquete .{result.PackageFormat}{sizeMb}.";
				}
				else
				{
					s_lastStatus = $"Ya tienes la última versión ({result.CurrentVersion}).";
				}
			}
			catch (Exception ex)
			{
				s_lastStatus = $"Error al comprobar actualizaciones: {ex.Message}";
			}
			finally
			{
				s_isBusy = false;
				await RunOnUiAsync(() =>
				{
					UpdateProgressBar.Visibility = Visibility.Collapsed;
					UpdateProgressBar.IsIndeterminate = false;
					SyncUpdateUi();
				});
			}
		}

		private async Task DownloadAndInstallUpdateAsync()
		{
			if (s_isBusy || s_pendingUpdate == null || !s_pendingUpdate.IsUpdateAvailable)
			{
				return;
			}

			s_isBusy = true;
			UpdateActionButton.IsEnabled = false;
			UpdateActionButton.Content = "Actualizando...";
			UpdateProgressBar.Visibility = Visibility.Visible;
			UpdateProgressBar.IsIndeterminate = true;

			try
			{
				var installResult = await GitHubUpdater.DownloadAndInstallAsync(
					s_pendingUpdate,
					(message, percent) =>
					{
						s_lastStatus = message;
						_ = RunOnUiAsync(() =>
						{
							UpdateStatusText.Text = message;
							if (percent.HasValue)
							{
								UpdateProgressBar.IsIndeterminate = false;
								UpdateProgressBar.Value = percent.Value;
							}
							else
							{
								UpdateProgressBar.IsIndeterminate = true;
							}
						});
					});

				s_lastStatus = installResult.Message;
				if (installResult.Success)
				{
					s_restartRequired = true;
					s_pendingUpdate = null;
					var installedVersion = installResult.Message;
					await RunOnUiAsync(() => RestartRequired?.Invoke(installedVersion));
				}
			}
			catch (Exception ex)
			{
				s_lastStatus = $"Error durante la actualización: {ex.Message}";
			}
			finally
			{
				s_isBusy = false;
				await RunOnUiAsync(() =>
				{
					UpdateProgressBar.Visibility = Visibility.Collapsed;
					UpdateProgressBar.IsIndeterminate = false;
					SyncUpdateUi();
				});
			}
		}

		private async Task RunOnUiAsync(Action action)
		{
			if (Dispatcher == null || Dispatcher.HasThreadAccess)
			{
				action();
				return;
			}

			await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
		}
	}
}
