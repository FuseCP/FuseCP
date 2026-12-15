// Copyright (C) 2026 FuseCP
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace FuseCP.Providers.DNS
{
	internal static class DnsCmd
	{
		private const int SegmentLength = 252;

		internal static string GetRelativeName(string zoneName, string host)
		{
			if (!Regex.IsMatch(zoneName, @"\A[a-zA-Z0-9_][a-zA-Z0-9_.-]*\z"))
			{
				throw new ArgumentException("Invalid DNS zone name.", nameof(zoneName));
			}

			if (string.IsNullOrEmpty(host) || host == "@" ||
			    string.Equals(host.TrimEnd('.'), zoneName, StringComparison.OrdinalIgnoreCase))
			{
				return "@";
			}

			string name = host.TrimEnd('.');
			if (name.EndsWith("." + zoneName, StringComparison.OrdinalIgnoreCase))
			{
				name = name[..^(zoneName.Length + 1)];
			}
			else if (host.EndsWith('.'))
			{
				throw new ArgumentException("The TXT record is outside the zone.", nameof(host));
			}

			if (!Regex.IsMatch(name, @"\A[a-zA-Z0-9_*][a-zA-Z0-9_.-]*\z"))
			{
				throw new ArgumentException("Invalid TXT record name.", nameof(host));
			}

			return name;
		}

		internal static void UpdateTxtRecord(string zoneName, string name, string text, bool delete)
		{
			if (text.Length > 30000)
			{
				throw new ArgumentException("TXT data exceeds the dnscmd command line limit.", nameof(text));
			}

			string folder = Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess
				? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative")
				: Environment.SystemDirectory;

			var startInfo = new ProcessStartInfo(Path.Combine(folder, "dnscmd.exe"))
			{
				WorkingDirectory = folder,
				UseShellExecute = false,
				CreateNoWindow = true
			};

			startInfo.ArgumentList.Add("localhost");
			startInfo.ArgumentList.Add(delete ? "/RecordDelete" : "/RecordAdd");
			startInfo.ArgumentList.Add(zoneName);
			startInfo.ArgumentList.Add(name);
			startInfo.ArgumentList.Add("TXT");

			// WMI leaves the original segment boundaries between the outer quotes.
			string[] parts = text.Split("\" \"", StringSplitOptions.None);
			if (delete)
			{
				foreach (string part in parts)
				{
					AddSegment(startInfo, part);
				}

				startInfo.ArgumentList.Add("/f");
			}
			else
			{
				string value = string.Concat(parts);
				if (value.Length == 0)
				{
					throw new ArgumentException("Missing TXT data.", nameof(text));
				}

				for (int i = 0; i < value.Length; i += SegmentLength)
				{
					AddSegment(startInfo, value.Substring(i, Math.Min(SegmentLength, value.Length - i)));
				}
			}

			using Process process = Process.Start(startInfo);
			if (!process.WaitForExit(30000))
			{
				throw new TimeoutException("dnscmd did not finish in 30 seconds. Check DNS before retrying.");
			}

			if (process.ExitCode != 0)
			{
				throw new InvalidOperationException($"dnscmd failed with exit code {process.ExitCode}.");
			}
		}

		private static void AddSegment(ProcessStartInfo startInfo, string part)
		{
			if (part.Length is 0 or > 255 || part.Any(c => c is < ' ' or > '~' or '"' or '\\') ||
			    string.Equals(part, "/f", StringComparison.OrdinalIgnoreCase))
			{
				throw new ArgumentException("Unsupported TXT segment. Use single-line, unquoted ASCII text.");
			}

			startInfo.ArgumentList.Add(part);
		}
	}
}
