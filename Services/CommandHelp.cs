namespace MonkeyTransferPlugin.Services;

internal static class CommandHelp {
	internal static bool IsHelpRequest(IReadOnlyList<string> args) =>
		(args.Count == 2) &&
		(args[1].Equals("--help", StringComparison.OrdinalIgnoreCase) || args[1].Equals("-h", StringComparison.OrdinalIgnoreCase));
}
