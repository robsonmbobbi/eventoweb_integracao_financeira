using EventoWeb.Comum.Negocio.Entidades.Financeiro;
using EventoWeb.Comum.Negocio.Entidades.IntegracaoFinanceira;
using EventoWeb.Comum.Negocio.Repositorios;
using EventoWeb.Comum.Negocio.Servicos;
using EventoWeb.Comum.Negocio.Servicos.IntegracaoFinanceira;
using EventoWeb.Comum.Negocio.Servicos.Notificacoes.RegistrosIntegracao;
using EventoWeb.Comum.Persistencia.Integracoes.Asaas;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace EventoWebIntegracaoFinanceira
{
    public class IntegracaoFinanceiraHostedService : BackgroundService
    {
        private readonly ILogger<IntegracaoFinanceiraHostedService> _logger;
        private readonly IContexto _contexto;
        private readonly IPersistencia<Conta> _contas;
        private readonly IRegistrosIntegracoesFinanceiras _registros;
        private readonly SrvNotificacaoCobrancaRecebida _SrvNotificacaoCobrancaRecebida;

        public IntegracaoFinanceiraHostedService(
            ILogger<IntegracaoFinanceiraHostedService> logger,
            IContexto contexto,
            IPersistencia<Conta> contas,
            IRegistrosIntegracoesFinanceiras registrosIntegracao,
            SrvNotificacaoCobrancaRecebida srvNotificacaoCobrancaRecebida
            )
        {
            _logger = logger;
            _contexto = contexto;
            _contas = contas;
            _registros = registrosIntegracao;
            _SrvNotificacaoCobrancaRecebida = srvNotificacaoCobrancaRecebida;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var intervalo = 30;
            _logger.LogInformation($"HostedServiceIntegracaoFinanceira iniciado. IntervalSeconds={intervalo}");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var pendentes = _registros.ListarPendentes();

                    foreach (var registro in pendentes.ToList())
                    {
                        try
                        {
                            _contexto.IniciarTransacao();

                            try
                            {
                                var servico = new SrvAtualizacaoCobranca(
                                    new Dictionary<EnumIntegracaoExterna, IIntegracaoExterna>()
                                    {
                                        { EnumIntegracaoExterna.Asaas, new IntegracaoFinanceiraAsaas() }
                                   },
                                    _registros,
                                    _contas,
                                    _SrvNotificacaoCobrancaRecebida);

                                await servico.Atualizar(registro);                                
                            }
                            catch (Exception ex)
                            {
                                registro.AdicionarLog(EnumTipoLog.Erro, ex.Message, JsonSerializer.Serialize(ex));
                                _registros.Atualizar(registro);

                                _logger.LogError(ex, "Erro na integração Id={Id}", registro.Id);
                            }
                            
                            _contexto.SalvarTransacao();                            
                        }
                        catch (Exception ex)
                        {
                            _contexto.CancelarTransacao();
                            _logger.LogError(ex, "Erro na transação para notificação Id={Id}", registro.Id);
                        }

                        await Task.Delay(1000, stoppingToken);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erro no loop de integrações");
                }

                await Task.Delay(intervalo, stoppingToken);
            }
        }
    }
}
