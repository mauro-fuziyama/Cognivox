using Cognivox.Adapters.Ami;
using Cognivox.Adapters.AudioSocket;
using Cognivox.Adapters.MySql;
using Cognivox.Adapters.Realtime;
using Cognivox.Application;
using Cognivox.Application.Operacoes;
using Cognivox.Application.Operacoes.Consulta;
using Cognivox.Application.Operacoes.Padrao;
using Cognivox.Application.Operacoes.Transportadora;
using Cognivox.Domain.Interfaces;
using Cognivox.Presentation;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<AmiOptions>()
    .BindConfiguration(AmiOptions.SectionName)
    .Validate(options => options.Username != "" && options.Secret != "", "Preencha Ami:Username e Ami:Secret")
    .ValidateOnStart();
builder.Services.AddOptions<RealtimeOptions>()
    .BindConfiguration(RealtimeOptions.SectionName)
    .Validate(options => options.ApiKey != "", "Preencha OpenAiRealtime:ApiKey")
    .Validate(options => options.Model != "", "Preencha OpenAiRealtime:Model")
    .ValidateOnStart();
builder.Services.AddOptions<AudioSocketOptions>().BindConfiguration(AudioSocketOptions.SectionName);

builder.Services.AddSingleton<ICallSessionRegistry, CallSessionRegistry>();
builder.Services.AddSingleton<ICallHandler, VoiceCallHandler>();

// Para criar um tipo de atendimento: implemente IOperacao, registre aqui e associe
// os números em Operacoes:PorNumeroDiscado no appsettings.json.
var opcoesDaOperacaoTransportadora = builder.Configuration.GetSection(OperacaoTransportadoraOptions.SectionName)
    .Get<OperacaoTransportadoraOptions>() ?? new OperacaoTransportadoraOptions();
if (opcoesDaOperacaoTransportadora.EsperaPeloCliente <= TimeSpan.Zero)
    throw new InvalidOperationException($"{OperacaoTransportadoraOptions.SectionName}:EsperaPeloCliente deve ser maior que zero");
builder.Services.AddSingleton(opcoesDaOperacaoTransportadora);
var opcoesDaOperacaoConsulta = builder.Configuration.GetSection(OperacaoConsultaOptions.SectionName)
    .Get<OperacaoConsultaOptions>() ?? new OperacaoConsultaOptions();
if (opcoesDaOperacaoConsulta.EsperaPeloCliente <= TimeSpan.Zero)
    throw new InvalidOperationException($"{OperacaoConsultaOptions.SectionName}:EsperaPeloCliente deve ser maior que zero");
builder.Services.AddSingleton(opcoesDaOperacaoConsulta);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOperacao<OperacaoPadrao>(OperacaoPadrao.Nome);
builder.Services.AddOperacao<OperacaoTransportadora>(OperacaoTransportadora.Nome);
builder.Services.AddOperacao<OperacaoConsulta>(OperacaoConsulta.Nome);
builder.Services.AddSingleton<IOperacaoFactory>(services => new OperacaoFactory(
    services.GetServices<OperacaoRegistrada>(),
    builder.Configuration.GetSection("Operacoes:PorNumeroDiscado").Get<Dictionary<string, string>>() ?? [],
    services.GetRequiredService<ILogger<OperacaoFactory>>()));

var bancoTransportadora = builder.Configuration.GetConnectionString("banco_transportadora");
if (string.IsNullOrEmpty(bancoTransportadora))
    throw new InvalidOperationException("Preencha ConnectionStrings:banco_transportadora");
builder.Services.AddSingleton<ITransportadoraConsultas>(_ => new MySqlTransportadoraConsultas(bancoTransportadora));

var bancoConsulta = builder.Configuration.GetConnectionString("banco_consulta");
if (string.IsNullOrEmpty(bancoConsulta))
    throw new InvalidOperationException("Preencha ConnectionStrings:banco_consulta");
builder.Services.AddSingleton<IConsultasMedicas>(_ => new MySqlConsultasMedicas(bancoConsulta));

builder.Services.AddSingleton<AmiEventHandler>();
builder.Services.AddSingleton<AmiClient>();
builder.Services.AddSingleton<ICallControl, AmiCallControl>();
builder.Services.AddSingleton<IVoiceModel, RealtimeVoiceModel>();

builder.Services.AddHostedService(services => services.GetRequiredService<AmiClient>());
builder.Services.AddHostedService<AudioSocketServer>();

await builder.Build().RunAsync();
