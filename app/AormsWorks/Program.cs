// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WinRT;

namespace AormsWorks;

public static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Any(arg => arg.Equals("--ai-host", StringComparison.OrdinalIgnoreCase) || arg.Equals("--ai-host-stop", StringComparison.OrdinalIgnoreCase)))
            return 0;

        // A project file or a drawing given to a second AORMS-Works goes to the one that already runs (docs/ops-first-workflow.md 16.4): no second window.
        var request = Office.Shared.StartupRequest.Parse(args);
        if (request.Kind != Office.Shared.StartupKind.None && Office.Shared.OpsInstance.TryForward(request, TimeSpan.FromMilliseconds(1500)))
            return 0;

        ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(
                DispatcherQueue.GetForCurrentThread());
            System.Threading.SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
        return 0;
    }
}
