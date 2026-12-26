using System;
using System.Diagnostics.CodeAnalysis;

Run();

[DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(DeploymentCheck.Order))]
[DynamicDependency("Round(System.Decimal,System.Int32)", typeof(Math))]
static void Run() => DeploymentCheck.Verify();
