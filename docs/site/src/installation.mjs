/**
 * @param {string} id
 * @param {string | undefined} version
 */
export function installationCommands(id, version) {
  return {
    cli: 'dotnet add package ' + id + (version ? ' --version ' + version : ' --prerelease'),
    console: 'Install-Package ' + id + (version ? ' -Version ' + version : ' -IncludePrerelease'),
    reference: '<PackageReference Include="' + id + '" Version="' + (version || 'VERSION') + '" />',
  };
}
