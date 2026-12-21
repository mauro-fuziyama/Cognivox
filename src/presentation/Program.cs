using Cognivox.Adapters.Ami;
using Cognivox.Adapters.AudioSocket;
using Cognivox.Adapters.Realtime;
using Cognivox.Application;
using Cognivox.Application.Tools;
using Cognivox.Domain.Interfaces;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<AmiOptions>()
    .BindConfiguration(AmiOptions.SectionName)
    .Validate(options => options.Username != "" && options.Secret != "", "Preencha Ami:Username e Ami:Secret")
    .ValidateOnStart();
builder.Services.AddOptions<RealtimeOptions>()
    .BindConfiguration(RealtimeOptions.SectionName)
    .Validate(options => options.ApiKey != "", "Preencha OpenAiRealtime:ApiKey")
    .ValidateOnStart();
builder.Services.AddOptions<AudioSocketOptions>().BindConfiguration(AudioSocketOptions.SectionName);

builder.Services.AddSingleton<ICallSessionRegistry, CallSessionRegistry>();
builder.Services.AddSingleton<CallToolExecutor>();
builder.Services.AddSingleton<ICallHandler, VoiceCallHandler>();

builder.Services.AddSingleton<AmiEventHandler>();
builder.Services.AddSingleton<AmiClient>();
builder.Services.AddSingleton<ICallControl, AmiCallControl>();
builder.Services.AddSingleton<IVoiceModel, RealtimeVoiceModel>();

builder.Services.AddHostedService(services => services.GetRequiredService<AmiClient>());
builder.Services.AddHostedService<AudioSocketServer>();

await builder.Build().RunAsync();
