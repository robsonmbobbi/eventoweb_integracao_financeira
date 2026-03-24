using EventoWeb.Comum.Negocio.Repositorios;
using EventoWeb.Comum.Negocio.Servicos.IntegracaoFinanceira;
using EventoWeb.Comum.Negocio.Servicos.Notificacoes.RegistrosIntegracao;
using EventoWeb.Comum.Persistencia.Mapeamentos;
using EventoWeb.Comum.Persistencia.Repositorios;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NHibernate;
using NHibernate.Cfg;
using NHibernate.Mapping.ByCode;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);

var databaseSection = builder.Configuration.GetSection("Database");
var connectionString = databaseSection.GetValue<string>("ConnectionString")
                        ?? throw new InvalidOperationException("Database:ConnectionString nao configurado.");
var nhDialect = databaseSection.GetValue<string>("Dialect")
               ?? "NHibernate.Dialect.MySQL5Dialect";
var nhDriver = databaseSection.GetValue<string>("Driver")
              ?? "NHibernate.Driver.MySqlDataDriver";

builder.Services.AddSingleton(_ =>
{
    NHibernate.Cfg.Environment.UseReflectionOptimizer = false;
    var configuration = new Configuration();
    configuration.SetProperty(NHibernate.Cfg.Environment.ConnectionProvider,
        "NHibernate.Connection.DriverConnectionProvider");
    configuration.SetProperty(NHibernate.Cfg.Environment.ConnectionString, connectionString);
    configuration.SetProperty(NHibernate.Cfg.Environment.Dialect, nhDialect);
    configuration.SetProperty(NHibernate.Cfg.Environment.ConnectionDriver, nhDriver);
    var mapper = new ModelMapper();
    var mappingAssembly = typeof(InscricaoMapping).Assembly;
    mapper.AddMappings(mappingAssembly.GetExportedTypes());
    configuration.AddMapping(mapper.CompileMappingForAllExplicitlyAddedEntities());

    return configuration.BuildSessionFactory();
});
builder.Services.AddScoped((provider) => {
    var factory = provider.GetService<ISessionFactory>() ??
                  throw new ArgumentNullException(nameof(ISessionFactory));

    return new ContextoNH(factory.OpenSession());
});

builder.Services.AddScoped<IContexto>(p => p.GetRequiredService<ContextoNH>());
builder.Services.AddScoped(p => p.GetRequiredService<ContextoNH>().RegistrosIntegracoesFinanceiras);
builder.Services.AddScoped(p => p.GetRequiredService<ContextoNH>().Contas);
builder.Services.AddScoped(p => p.GetService<ContextoNH>()!.ModelosMensagemNotificacao);
builder.Services.AddScoped(p => p.GetService<ContextoNH>()!.MensagensNotificacao);
builder.Services.AddScoped<SrvNotificacaoCobrancaRecebida>();


builder.Services.AddHostedService<EventoWebIntegracaoFinanceira.IntegracaoFinanceiraHostedService>();

var app = builder.Build();

app.Run();