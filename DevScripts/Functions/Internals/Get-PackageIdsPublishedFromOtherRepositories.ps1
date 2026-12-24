# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Get-PackageIdsPublishedFromOtherRepositories {
    <#
    .SYNOPSIS
    Gets the Compze package ids that are published from their own repository rather than from this one

    .DESCRIPTION
    These ids have no project in this solution and never will, yet they are ours and very much alive.
    From nuget.org's side they are indistinguishable from an id we retired, so every command that
    reasons about "our packages" from there has to know about them.

    The packages each repository releases now (dev_docs/strategic/library-extraction-plan.md says where each library
    lives): add a package here when it moves out of this repository.

    .OUTPUTS
    Array of package ids
    #>
    [CmdletBinding()]
    param()

    $packageIdsByRepository = [ordered]@{
        'https://github.com/mlidbom/Compze.DbPool'                             = @('Compze.DbPool', 'Compze.DbPool.MicrosoftSql', 'Compze.DbPool.MySql', 'Compze.DbPool.PostgreSql', 'Compze.DbPool.Service', 'Compze.DbPool.ServiceClient', 'Compze.DbPool.Sqlite')
        #todo: Record Compze.Contracts in RetiredNuGetPackageIds.txt, with Compze.Internals.Contracts as what replaced it, once no
        #   package that we still release requires it. Until then C-Get-RetiredNuGetPackageStatus lists it as unrecorded. Recorded
        #   sooner, C-Unlist-RetiredNuGetPackages would unlist a package that others, such as Compze.Threading 0.32.1, still require.
        'https://github.com/mlidbom/Compze.Utilities'                          = @('Compze.Internals.Contracts', 'Compze.Must', 'Compze.SystemBX', 'Compze.Threading', 'Compze.Threading.Interprocess', 'Compze.Threading.Testing', 'Compze.Underscore', 'Compze.Unit', 'Compze.xUnit', 'Compze.xUnitBDD', 'Compze.xUnitMatrix')
        'https://github.com/mlidbom/Compze.Build.InternalizedSourceReferences' = @('Compze.Build.InternalizedSourceReferences')
        'https://github.com/mlidbom/Compze.DependencyInjection'                = @('Compze.DependencyInjection', 'Compze.DependencyInjection.Autofac', 'Compze.DependencyInjection.Autofac.Extensions.Hosting', 'Compze.DependencyInjection.Extensions.Hosting', 'Compze.DependencyInjection.Microsoft', 'Compze.DependencyInjection.Microsoft.Extensions.Hosting')
        'https://github.com/mlidbom/Compze.TypeIdentifiers'                    = @('Compze.TypeIdentifiers', 'Compze.TypeIdentifiers.DependencyInjection', 'Compze.Internals.TypeIdentifiers.Interning', 'Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql', 'Compze.Internals.TypeIdentifiers.Interning.MySql', 'Compze.Internals.TypeIdentifiers.Interning.PostgreSql')
        'https://github.com/mlidbom/Compze.Tessaging'                          = @('Compze.Hosting', 'Compze.Hosting.Testing', 'Compze.Tessaging', 'Compze.Tessaging.Abstractions', 'Compze.Tessaging.Hosting.Testing', 'Compze.Tessaging.MicrosoftSql', 'Compze.Tessaging.MySql', 'Compze.Tessaging.PostgreSql')
        'https://github.com/mlidbom/Compze.Infrastructure'                     = @('Compze.Abstractions', 'Compze.Internals.SystemBX', 'Compze.Internals.Testing', 'Compze.Internals.Logging', 'Compze.Internals.Logging.Serilog', 'Compze.Internals.Serialization', 'Compze.Serialization.Testing', 'Compze.SerializedData', 'Compze.Internals.TransactionsBX', 'Compze.Internals.UnitOfWork', 'Compze.UnitOfWork', 'Compze.Internals.Sql.Common', 'Compze.Internals.Sql.MicrosoftSql', 'Compze.Internals.Sql.MySql', 'Compze.Internals.Sql.PostgreSql', 'Compze.Internals.Sql.SerializedData', 'Compze.Sql.MicrosoftSql', 'Compze.Sql.MicrosoftSql.Testing', 'Compze.Sql.MySql', 'Compze.Sql.MySql.Testing', 'Compze.Sql.PostgreSql', 'Compze.Sql.PostgreSql.Testing', 'Compze.Sql.Testing')
    }
    return @($packageIdsByRepository.Values | ForEach-Object { $_ })
}
