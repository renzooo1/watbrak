using System.Text;
using Watbrak;

Console.OutputEncoding = new UTF8Encoding(false);

return Cli.Run(args, Console.In, Console.IsInputRedirected, Console.Out, Console.Error, Language.OfSystem());
