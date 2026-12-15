using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace Terminals.Security.Vaults
{
    /// <summary>
    /// Access to environment variables, command line tools and HTTP used by vault providers.
    /// Replaceable in tests.
    /// </summary>
    internal interface IVaultEnvironment
    {
        string GetVariable(string name);

        /// <summary>
        /// Runs command line tool without window, returns its standard output.
        /// Throws <see cref="VaultException"/>, if the tool isn't available, fails or times out.
        /// </summary>
        string RunCommand(string fileName, params string[] arguments);

        /// <summary>
        /// Like <see cref="RunCommand"/>, but writes the input as one line to standard input of the tool.
        /// </summary>
        string RunCommandWithInput(string fileName, string input, params string[] arguments);

        /// <summary>
        /// Like <see cref="RunCommand"/>, but sets additional environment variables of the tool process.
        /// The variables are visible only to the tool, not to the whole application.
        /// </summary>
        string RunCommandWithVariables(string fileName, IDictionary<string, string> variables, params string[] arguments);

        /// <summary>
        /// Returns response body of HTTP GET request, throws <see cref="VaultException"/> on failure.
        /// </summary>
        string HttpGet(Uri uri, IDictionary<string, string> headers);
    }

    internal class VaultEnvironment : IVaultEnvironment
    {
        private static readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

        private static readonly Lazy<HttpClient> httpClient = new Lazy<HttpClient>(() => new HttpClient { Timeout = timeout });

        public string GetVariable(string name)
        {
            return Environment.GetEnvironmentVariable(name);
        }

        /// <summary>
        /// Tools installed by npm or Azure CLI are batch files (bw.cmd, az.cmd), so they are started by cmd.exe.
        /// </summary>
        public string RunCommand(string fileName, params string[] arguments)
        {
            return this.RunCommandWithInput(fileName, null, arguments);
        }

        public string RunCommandWithInput(string fileName, string input, params string[] arguments)
        {
            return Run(fileName, input, null, arguments);
        }

        public string RunCommandWithVariables(string fileName, IDictionary<string, string> variables, params string[] arguments)
        {
            return Run(fileName, null, variables, arguments);
        }

        private static string Run(string fileName, string input, IDictionary<string, string> variables, string[] arguments)
        {
            var commandLine = new StringBuilder("/d /c \"").Append(fileName);
            foreach (string argument in arguments)
            {
                commandLine.Append(' ').Append(QuoteArgument(argument));
            }

            commandLine.Append('"');
            var startInfo = new ProcessStartInfo("cmd.exe", commandLine.ToString())
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            if (variables != null)
            {
                foreach (KeyValuePair<string, string> variable in variables)
                {
                    startInfo.EnvironmentVariables[variable.Key] = variable.Value;
                }
            }

            try
            {
                using (Process process = Process.Start(startInfo))
                {
                    if (input != null)
                        process.StandardInput.WriteLine(input);

                    // no interactive prompts, the tool has to fail instead of waiting for input
                    process.StandardInput.Close();
                    Task<string> output = process.StandardOutput.ReadToEndAsync();
                    Task<string> error = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit((int)timeout.TotalMilliseconds))
                    {
                        process.Kill();
                        throw new VaultException(string.Format("Command '{0}' didn't finish in {1} seconds.", fileName, timeout.TotalSeconds));
                    }

                    if (process.ExitCode != 0)
                        throw new VaultException(string.Format("Command '{0}' failed with exit code {1}: {2}",
                            fileName, process.ExitCode, error.Result.Trim()));

                    return output.Result;
                }
            }
            catch (System.ComponentModel.Win32Exception exception)
            {
                throw new VaultException(string.Format("Unable to run command '{0}'.", fileName), exception);
            }
        }

        /// <summary>
        /// Arguments are passed through cmd.exe, so characters with special meaning there aren't allowed.
        /// </summary>
        internal static string QuoteArgument(string argument)
        {
            if (argument.IndexOfAny(new[] { '"', '&', '|', '<', '>', '^', '%', '!', '\r', '\n' }) >= 0)
                throw new VaultException("Vault reference contains not allowed character.");

            return argument.IndexOf(' ') >= 0 ? "\"" + argument + "\"" : argument;
        }

        public string HttpGet(Uri uri, IDictionary<string, string> headers)
        {
            try
            {
                return Task.Run(() => SendAsync(uri, headers)).GetAwaiter().GetResult();
            }
            catch (HttpRequestException exception)
            {
                throw new VaultException(string.Format("Request to '{0}' failed.", uri.GetLeftPart(UriPartial.Authority)), exception);
            }
            catch (TaskCanceledException exception)
            {
                throw new VaultException(string.Format("Request to '{0}' timed out.", uri.GetLeftPart(UriPartial.Authority)), exception);
            }
        }

        private static async Task<string> SendAsync(Uri uri, IDictionary<string, string> headers)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
            {
                foreach (KeyValuePair<string, string> header in headers)
                {
                    if (header.Key == "Authorization")
                        request.Headers.Authorization = AuthenticationHeaderValue.Parse(header.Value);
                    else
                        request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                using (HttpResponseMessage response = await httpClient.Value.SendAsync(request).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        throw new VaultException(string.Format("Request to '{0}' failed with status {1} ({2}).",
                            uri.GetLeftPart(UriPartial.Authority), (int)response.StatusCode, response.ReasonPhrase));

                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
        }
    }
}
