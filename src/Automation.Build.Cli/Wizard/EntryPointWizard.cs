using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Runtime.Cli.Wizard;

namespace Anarchy.Toolkit.Automation.Build.Cli.Wizard;

/// <summary>Collects per-application runtime choices without saving preferences.</summary>
internal static class EntryPointWizard
{
    public static ApplicationSpec Ask(IWizardPrompter prompter, ApplicationSpec app)
    {
        switch (app.Kind)
        {
            // A command-line application has a single entry point: no container or Lambda to choose.
            case ApplicationKind.Cli:
                return app;

            case ApplicationKind.Ui:
                var container = prompter.SelectOne("Which entry point should the UI use?",
                                                   [false, true],
                                                   value => value ?
                                                       "Extended (container support)" :
                                                       "Simplified (local web host)");

                return app with
                {
                    Container = container
                };
        }

        if (app.IsWebHost)
        {
            var container = prompter.Confirm("Add a container web entry point?",
                                             false);

            var apiLambda = app.Kind == ApplicationKind.Api && prompter.Confirm(
                "Add an API Gateway Lambda entry point?",
                false);

            return app with
            {
                Container = container,
                ApiLambda = apiLambda,
                ResponseStreaming = apiLambda && prompter.Confirm("Add a response-streaming Lambda entry point?", false)
            };
        }

        var mode = prompter.SelectOne("How should the job run locally?",
                                      [JobExecutionMode.Worker, JobExecutionMode.Once],
                                      value => value == JobExecutionMode.Worker ?
                                          "Long-running worker" :
                                          "Run once and exit");

        var containerJob = mode == JobExecutionMode.Worker &&
                           prompter.Confirm(
                               "Run the worker in a container (health endpoints in process, port from PORT)?",
                               false);

        var eventLambda = prompter.Confirm("Add a scheduled Lambda entry point?",
                                           false);

        return app with
        {
            JobMode = mode,
            Container = containerJob,
            EventLambda = eventLambda
        };
    }
}
