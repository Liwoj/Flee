using System;
using System.Diagnostics.CodeAnalysis;

Run();

[DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(DeploymentCheck.Order))]
[DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(Math))]
static void Run() => DeploymentCheck.Verify();
