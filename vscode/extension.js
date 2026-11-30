// vscode/extension.js
const vscode = require('vscode');

function trimText(text) {
  return text
    .replace(/[ \t]+(?=\r?$)/gm, '')
    .replace(/[ \t\r\n]+$/, '');
}

function activate(context) {
  const command = vscode.commands.registerCommand(
    'wtTrim.copy',
    async () => {
      if (!vscode.window.activeTerminal) {
        return;
      }

      await vscode.commands.executeCommand(
        'workbench.action.terminal.selectAll'
      );

      await vscode.commands.executeCommand(
        'workbench.action.terminal.copyAndClearSelection'
      );

      const text = await vscode.env.clipboard.readText();
      const trimmed = trimText(text);

      if (text !== trimmed) {
        await vscode.env.clipboard.writeText(trimmed);
      }
    }
  );

  context.subscriptions.push(command);
}

function deactivate() {}

module.exports = { activate, deactivate };
