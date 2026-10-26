# Linked Work: Todoist, Google Calendar, Evernote, and SharePoint

Implemented in the F: drive PD Quick and RocketSim working copies, October 25, 2026.

See the [SharePoint backlog guide](SHAREPOINT_BACKLOG.md) for Microsoft 365 setup, list preparation, and direct Todoist publication without Power Automate.

## Start here

1. Open **Integrations…** in the main navigation to connect an account.
2. Open a project and select **Linked Work / Integrations…** near its header.
3. Select a provider and account, click **Load destinations**, select the desired Todoist project, calendar, Evernote notebook, or SharePoint list, then **Save destination**.
4. Select an engineering object. Click **Create…**, review the account, destination, title and all content, and choose **Create and link** or **Queue locally**.
5. To reuse an item, enter search text, click **Search**, select a result and click **Link selected**.

**Linked Work…** is also available in the saved System, Component, Design, Analysis, Mission, and Requirement editors. New objects must be saved first. The project window additionally offers WBS structures/elements, mission elements, saved test objects, simulations and OOSEM template steps when those tables exist. The controls use stable object IDs, not names or WBS codes.

Each application has its own database, account credentials, project destinations and link records. Sharing a cloud account between applications is explicit. Completing a cloud task never changes requirement verification, analysis pass/fail, a test result, or a baseline.

## Account setup

### Todoist

Select **Todoist**, click **Connect…**, and paste your personal API token into the masked field. The app verifies the account using the current API v1 user endpoint. Tokens are saved in Windows Credential Manager, never in the repository or project JSON.

This release supports a personal-token connection. A distributed/public Todoist OAuth registration remains a separate release requirement; no confidential OAuth secret is embedded in either executable.

After connecting, load your projects and save the destination for this engineering project. Tasks support a title, description and optional date-only deadline (`yyyy-MM-dd`). Refresh retrieves the provider's completion state; PD Quick/RocketSim do not complete/reopen remote tasks or automatically mirror tasks into Calendar.

### Google Calendar

In Google Cloud, enable Calendar API, configure an OAuth consent screen, and create an OAuth client of type **Desktop app**. If the registration is in testing, add your Google account as a test user. Download the client JSON.

Select **GoogleCalendar**, click **Connect…**, select that JSON, and authorize in your normal browser. The app uses PKCE, state validation and a temporary IPv4 loopback callback. No administrator URL reservation or inbound internet endpoint is required. A cancelled sign-in closes the listener.

Requested permissions are calendar event access and read-only calendar-list access. Writable calendars are listed as destinations. The app protects the resulting tokens and client settings in Windows Credential Manager. The original client JSON is not copied into the repository.

Event start and end values must include their UTC offset, for example `2026-11-01T01:30-04:00`. This avoids silently interpreting an ambiguous daylight-saving time. For an all-day event, the end date is exclusive: October 25 to October 26 creates a one-day event. The selected calendar's default reminders apply. No attendees are added and no invitation/update emails are requested.

Google account policies, consent-screen publication and token expiry restrictions still apply. Use **Reconnect…** if the registration or account revokes access.

### SharePoint

Connect with a Microsoft Entra public desktop registration using delegated User.Read and Sites.Selected, with an explicit administrator grant on the chosen site. Load an existing list, save its destination and explicitly prepare its backlog columns. Create/link items, publish a linked backlog item to Todoist, and manually refresh completion. See [SharePoint backlog guide](SHAREPOINT_BACKLOG.md) for permissions, recovery and field ownership.

### Evernote

Select **Evernote** and click **Connect…**. The official MCP client connects only to `https://mcp.evernote.com/mcp`, discovers authorization, dynamically registers the client when supported, and opens Evernote sign-in in your browser. No LLM is involved.

The application discovers tool schemas and permits only notebook search, note search, note reading and note creation. Missing tools, unsupported required fields, unsupported responses and inability to select an explicit notebook produce a visible error rather than an assumed success. Note content cannot cause another tool to run.

Evernote MCP does not expose a verified account-identity tool in the documented tool set. Each new connection therefore gets an independent local identity. **Reconnect…** explicitly asks you to sign in to the same account before reusing its existing mappings. Do not use that action to change accounts; use **Connect…** to create a separate connection instead.

The MCP service is beta. Actual sign-in, notebook schemas and returned note shapes need acceptance testing with your account. Unsupported server capabilities remain unavailable. PDF report attachments are available through Calculation Notebook / Reports; see [MATLAB reporting](MATLAB_REPORTING.md). Other attachment types and editing remote note bodies are not enabled.

## Linked items and pending actions

- **Open** accepts only HTTPS URLs on the selected provider's trusted domains.
- **Refresh linked items** updates local display metadata without changing the engineering object or remote content. Changes made in the cloud are authoritative. This release has no local editor for cloud fields, so refresh never silently overwrites a remote edit.
- **Unlink** requires confirmation and removes only the local association. It does not delete anything in the cloud.
- **Export link metadata…** writes versioned JSON containing links and stable object references, without credentials or note bodies. Import/rebinding to another user's accounts is not enabled.
- **Queue locally** stores a reviewed create operation without transmitting it. Select it later and click **Send / retry selected**.
- A rate-limited operation remains queued for a later manual retry. The durable retry time respects the provider's Retry-After header, or uses bounded exponential backoff with jitter. An early retry is rejected. Requests have timeouts and response-size bounds.
- An interrupted create becomes **Needs review**. If the application exits mid-request, the durable state may remain **Sending**. Neither state is automatically replayed.
- To resolve either state, search in the same account, select the actual remote item, select the pending operation and click **Reconcile with search result**. Review the confirmation; this links the result and completes the pending operation.
- **Cancel queued action** requires confirmation. It prevents future local sending but cannot undo a request already accepted by the provider.
- **Disconnect** removes credentials, marks the account disconnected, and pauses queued actions. Existing links and remote items remain. Reconnection does not automatically transmit paused work.

Calendar create operations have deterministic event IDs. Todoist creates carry a persistent request ID. Evernote creates include the local operation ID in the note content. These help investigate a lost response. A local transaction commits the link and operation completion together.

Nothing synchronizes while the application is closed. Refresh is manual, and queued writes require an explicit action. There is no hosted service, webhook receiver or incoming internet access.

## Scheduling and iPad use

Todoist remains the owner of task scheduling. Calendar events created here are separate reviews/tests, not automatic copies of Todoist tasks. Keep Todoist's own Calendar integration as the task scheduling owner to avoid duplicate events.

Tasks, events and notes can be read in the providers' iPad apps or websites. Descriptions include readable app, project and object IDs. Requirement links use `pdq://requirement/<id>` or `rocketsim://requirement/<id>` on Windows. Running the Windows engineering application from an iPad still requires remote desktop software.

## Persistence and rollback

SharePoint schema version 2 also adds `SharePointTodoistPublication` for durable task publication results. The implementation creates additive `IntegrationSchema`, `IntegrationAccount`, `ProjectIntegration`, `ExternalItemLink`, `IntegrationOutbox` and `IntegrationAudit` tables in the existing app database. It does not alter existing engineering tables. Schema creation is transactional and repeatable.

Credentials are split into bounded, versioned Windows generic credentials when necessary. Token replacement publishes a new protected manifest before deleting old pieces. Disconnect removes the manifest and its pieces. Temporary authorization credentials are cleaned up after connection attempts.

Close the application and back up its database before deploying to an important working environment. To roll back, close the app and run the prior executable; the additive integration tables can remain. Retain a current database backup and reconnect credentials if you restore an older database. No rollback command deletes cloud items.

## SharePoint verification build

The latest adapter builds are in `F:\PDQuick\artifacts\sharepoint-build` and `F:\RocketSim\artifacts\sharepoint-build`. See the SharePoint guide for current test results and the live acceptance checks still required. Microsoft.Identity.Client 4.91.1 and Microsoft.IdentityModel.Abstractions 8.14.0 (MIT) are included in the vendor feed in addition to the original packages below.

## Build and verification

New dependency: official `ModelContextProtocol` **2.3.0** (Apache-2.0; .NET 10 compatible), plus its transitive dependencies. The 12 required packages are included under `vendor/ProductivityPackages`, configured as an additional local NuGet source in both repositories. Copies also exist in both local `.packages/feed` folders. PD Quick retains its configured NuGet source; RocketSim retains its existing bundled source. An exported offline development bundle must include the repositories' existing feeds as well as this new vendor feed.

Both apps were running during implementation. Verification builds therefore use separate outputs:

- `F:\PDQuick\artifacts\productivity-build\PD Quick.exe`
- `F:\RocketSim\artifacts\productivity-build\RocketSim.exe`

Close the old running instance before launching the corresponding verification executable. The usual shortcuts still point to the old output until the normal project is rebuilt after closing the app:

```powershell
dotnet build 'F:\PDQuick\PDQStudio\PDQStudio\PD Quick.csproj'
dotnet build 'F:\RocketSim\PDQStudio\PDQStudio\RocketSim.csproj'
```

The 36 dedicated integration tests in each repository cover app/project/account isolation, additive schema creation, reconnect identity, date-only tasks, daylight-saving offsets, all-day events, pagination, completion states, authorization errors, credential rotation/deletion, concurrent claims, interrupted requests, durable rate-limit backoff, browser callback/cancellation, Evernote capability/schema checks and explicit reconciliation. An offline WPF smoke harness renders the account window, project window and all three creation previews with temporary databases and no cloud actions.

Run `tools/Verify-ProductivityIntegrations.ps1` to check the integration source manifest; optionally pass `-PeerRoot` with the other repository's path to verify mirrored source parity. This check does not make either build depend on its sibling checkout.

Live account acceptance remains necessary: authorize each provider, create/link one disposable item in an explicitly selected test destination, change it remotely, refresh, restart, reconnect, and check it on an iPad. No personal cloud items were created during implementation.

## Remaining release work

The explicit create/link/open/refresh/unlink workflows and durable outbox are implemented. The following remain outside this first usable release:

- Live provider acceptance and registration/consent-screen publication for distribution.
- Distributed Todoist OAuth instead of a personal API token.
- Verified Evernote schema support and selected attachment uploads after basic live note tests pass.
- Optional incremental background reads, cursor-based caching, automatic retry scheduling and dashboard summaries. Manual retries already enforce durable backoff.
- Editing cloud content locally with conflict-resolution previews, recurring-event editing and custom reminders/attendees.
- Account-remapped JSON import and automatic cleanup of links when engineering objects are deleted.
- Broader object-specific entry points beyond the implemented editors; all listed object types remain selectable from the project Linked Work window.

Always-on hosting, webhooks, autonomous task generation, automatic invitations and remote deletion remain intentionally deferred, as in the original plan.

## Official references

- [Todoist API v1](https://developer.todoist.com/api/v1/)
- [Google desktop OAuth](https://developers.google.com/identity/protocols/oauth2/native-app)
- [Google Calendar event creation](https://developers.google.com/workspace/calendar/api/v3/reference/events/insert)
- [Evernote MCP authentication](https://dev.evernote.com/mcp/authentication)
- [Evernote MCP tools](https://dev.evernote.com/mcp/tools)
- [Official C# MCP SDK](https://github.com/modelcontextprotocol/csharp-sdk)

## Calculation notebooks and reports

See [MATLAB reporting](MATLAB_REPORTING.md) for live-script associations, PDF export/import, formal report templates, Simulink model reports, and PDF publication to Evernote. Report publication is separate from engineering verification.
