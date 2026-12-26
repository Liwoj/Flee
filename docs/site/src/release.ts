export const packageVersion = import.meta.env.PUBLIC_FLEE_VERSION?.trim();

if (packageVersion && !/^\d+\.\d+\.\d+(?:-[\w.-]+)?$/.test(packageVersion)) {
  throw new Error('Invalid PUBLIC_FLEE_VERSION');
}

export const versionLabel = packageVersion
  ? packageVersion + (packageVersion.includes('-') ? ' (prerelease)' : '')
  : 'Development build';
