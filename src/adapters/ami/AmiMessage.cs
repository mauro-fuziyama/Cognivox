using System.Text;

namespace Cognivox.Adapters.Ami;

/// <summary>Bloco "Chave: valor" do protocolo AMI, terminado por linha em branco.</summary>
public sealed class AmiMessage
{
    private const string LineEnd = "\r\n";
    private readonly List<KeyValuePair<string, string>> _headers = [];

    public string? this[string headerName] =>
        _headers.Find(header => header.Key?.Equals(headerName, StringComparison.OrdinalIgnoreCase) == true).Value;

    public static AmiMessage ForAction(string actionName) => new AmiMessage().With("Action", actionName);

    public AmiMessage With(string headerName, string headerValue)
    {
        // Uma quebra de linha permitiria injetar outra ação AMI.
        if (headerValue.AsSpan().ContainsAny('\r', '\n'))
            throw new ArgumentException($"Quebra de linha não permitida no cabeçalho {headerName}", nameof(headerValue));

        _headers.Add(new(headerName, headerValue));
        return this;
    }

    public string Serialize()
    {
        var text = new StringBuilder();
        foreach (var (headerName, headerValue) in _headers)
            text.Append(headerName).Append(": ").Append(headerValue).Append(LineEnd);

        return text.Append(LineEnd).ToString();
    }

    /// <summary>Lê a próxima mensagem. Devolve null quando a conexão termina.</summary>
    public static async Task<AmiMessage?> ReadAsync(TextReader reader, CancellationToken cancellationToken)
    {
        var message = new AmiMessage();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.Length > 0)
                message.AddLine(line);
            else if (message._headers.Count > 0)
                return message;
        }

        return null;
    }

    private void AddLine(string line)
    {
        var separatorIndex = line.IndexOf(':');
        if (separatorIndex > 0)
            _headers.Add(new(line[..separatorIndex], line[(separatorIndex + 1)..].Trim()));
    }
}
