using System.Reflection;
using System.Runtime.InteropServices;
using ClipboardInspector.App.Localization;
using ClipboardInspector.Core.Reporting;

namespace ClipboardInspector.App.Services;

/// <summary>Information shown in the About dialog (FR-18, design 7.3).</summary>
/// <param name="ProductName">Software name.</param>
/// <param name="Version">Version number; the same value as <c>--version</c>.</param>
/// <param name="Platform">Name and version of the running OS and the CPU architecture.</param>
/// <param name="License">License name.</param>
/// <param name="Copyright">Copyright notice required by the MIT License.</param>
/// <param name="RepositoryUrl">GitHub repository URL.</param>
public sealed record AboutInfo(string ProductName, string Version, string Platform, string License, string Copyright, Uri RepositoryUrl)
{
    /// <summary>The GitHub repository of this project.</summary>
    public static readonly Uri GitHubRepository = new("https://github.com/akiratamcat/Clipboard-Inspector");

    /// <summary>The license of this project.</summary>
    public const string LicenseName = "MIT License";

    /// <summary>Creates the information for the running application.</summary>
    public static AboutInfo Create() => new(
        Strings.AppTitle,
        ReportBuilder.ToolVersion,
        $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})",
        LicenseName,
        typeof(AboutInfo).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty,
        GitHubRepository);
}
