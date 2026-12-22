# AI intent evaluation

There is currently no live-model evaluation runner or case corpus in the solution. The regular xUnit tests use fakes and run without OpenAI or a physical Bridge.

For a future comparison, use the same fake Hue catalog and requests with both approaches, including clear and ambiguous requests, duplicate scene names, group associations, invalid values, and contextual follow-ups. Call `PlanAsync` without executing the resulting actions. Compare task success and safe abstention first, then model and tool call counts and latency. Live OpenAI calls may incur charges and model outputs vary, so repeat the same cases before drawing conclusions.

The approach can be changed at runtime with the selector in the chat UI. `AI:Approach` in `appsettings.json` or user secrets sets the initial approach; supported values are `structured` and `tools`. To show application-to-model requests and responses in the chat, set `AI:LogConversation` to `true` in local configuration.
