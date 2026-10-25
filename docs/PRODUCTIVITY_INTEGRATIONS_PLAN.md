# Todoist, Google Calendar, and Evernote integration plan

**Applications:** PD Quick and RocketSim on the F: development drive
**Date:** October 25, 2026
**Status:** Initial explicit workflows implemented October 25, 2026. Accounts are not connected. See [implementation and setup guide](PRODUCTIVITY_INTEGRATIONS.md) for verification, setup and remaining release work.
**Working copies:** `F:\PDQuick` and `F:\RocketSim`

## 1. Outcome and scope

Enable a user to connect engineering work in either application to tasks in Todoist, scheduled events in Google Calendar, and notes in Evernote. Preserve each application's independent projects, database, and identity.

| Service | Role | First useful result |
| --- | --- | --- |
| Todoist | Work planning and follow-up | Create or link a task for an OOSEM step, WBS element, requirement, system, component, analysis, or test. |
| Google Calendar | Time and coordination | Schedule a review or test against a project or engineering object and show upcoming events. |
| Evernote | Working notes and decisions | Link an existing note, create a decision record, or save a selected analysis summary. |

The integration is generic. It must not introduce UAV-specific functionality into RocketSim, or SPP/Missile Datcom functionality into PD Quick.

Completing a task must never automatically pass an engineering test, verify a requirement, complete a simulation, or create a configuration baseline. Those actions retain their existing evidence and review requirements.

## 2. Initial product decisions

1. Use direct provider APIs for Todoist and Google Calendar. Use Evernote's official remote MCP service behind a dedicated adapter.
2. Start with explicit **Create**, **Link Existing**, **Open**, **Refresh**, and **Unlink** actions. Add automatic synchronization only after these actions are reliable.
3. Keep engineering objects authoritative in the application's SQLite database. Todoist owns task completion; Calendar owns event scheduling; Evernote owns note content.
4. Do not expose the desktop to incoming internet requests in the first release. Refresh while the application is running, using provider-supported incremental reads where available.
5. Default to one selected Todoist project, calendar, and notebook per local project. Allow multiple linked items and optional per-item destination overrides.
6. Keep connections separate between applications by default. A user may explicitly select the same cloud account or destination in both apps, but IDs from one local database must never be inferred to belong to the other.
7. Do not require an LLM to use Evernote. The application can invoke a small, explicit allowlist of MCP tools from its normal UI commands.

## 3. Provider capabilities and feasibility gates

### Todoist

The current developer platform exposes projects, sections, tasks, comments, and a sync endpoint. Personal API tokens are suitable for an initial single-user prototype; OAuth is the target for a distributed application. Use the current API v1 documentation, not retired REST v2 or Sync v9 examples. [Todoist developer platform](https://developer.todoist.com/), [API reference](https://developer.todoist.com/api/v1/).

Before implementation, verify task dates, recurring tasks, pagination, completion/reopening, rate limits, retry identifiers, and the supported public-client OAuth flow. Do not embed a confidential client secret in a desktop executable. If a selected OAuth flow requires a server-side secret, make the hosted exchange an explicit architectural decision rather than silently adding a server dependency.

### Google Calendar

Use Calendar API v3 with OAuth for an installed desktop application, an external browser, and the supported PKCE/loopback flow. Configure the consent screen and request only the scopes needed by the enabled features. Validate refresh-token behavior and any testing/publishing restrictions before distributing the application. [Desktop authorization](https://developers.google.com/identity/protocols/oauth2/native-app), [consent and scopes](https://developers.google.com/workspace/guides/configure-oauth-consent).

Calendar supports incremental synchronization. Persist cursors only after all pages have been applied successfully; handle an invalid cursor by rebuilding the remote cache without deleting local engineering objects. Server push notifications require an HTTPS receiver, so defer them from the desktop-only release. [Incremental synchronization](https://developers.google.com/workspace/calendar/api/guides/sync), [push notifications](https://developers.google.com/workspace/calendar/api/guides/push).

### Evernote

Use the official endpoint `https://mcp.evernote.com/mcp` and its OAuth authorization. The documented tools include searching, reading, creating and editing notes, managing notebooks/tags, and attachment operations. Discover capabilities on connection and enable only features supported by the actual account and server. The service is currently beta. [Quickstart](https://dev.evernote.com/mcp/quickstart), [authentication](https://dev.evernote.com/mcp/authentication), [tools](https://dev.evernote.com/mcp/tools), [limitations](https://dev.evernote.com/mcp/limitations).

Run an early .NET 10 compatibility spike covering remote transport, OAuth redirects, token refresh, note formatting, and attachment upload. Prefer the supported .NET MCP client after verifying its release and license. If the spike is blocked, ship user-pasted Evernote links first and keep account-connected features disabled; do not silently fall back to obsolete developer-token instructions.

## 4. Application experience

### Connections and project setup

Add a distinct **Integrations...** entry at application level, separate from the existing engineering Configuration/baseline window. It opens a connection manager with a tab for each provider:

- **Connect**, **Disconnect**, **Reconnect**, and **Test Connection**.
- Signed-in account, granted capabilities, and last successful refresh.
- Clear errors for expired access, missing permissions, unavailable services, and offline operation.

Add **Project Integrations...** near the project controls. Select existing cloud destinations from searchable lists; creating a new destination is a separate explicit action. Show the selected account with every destination to prevent sending data to the wrong workspace.

### Linked work on engineering objects

Add a reusable **Linked Work** panel to the appropriate object editors and a project-wide view. Each row shows provider, title, status, due/event date, destination, and last refresh.

| Action | Behavior |
| --- | --- |
| Create Todoist Task | Preview task title, description, project/section, dates and local object reference, then create and link it. |
| Schedule Event | Edit calendar, time zone, start/end, reminder and description before creating an event. Default to no attendees. |
| Link Existing | Search within the selected cloud account/destination and attach the chosen remote item to the local object. |
| Create Evernote Note | Preview a note title, notebook, tags, and selected content. |
| Open | Open the provider's trusted web/app URL. |
| Refresh | Update the cached status/content summary without changing engineering evidence. |
| Unlink | Confirm and remove only the local association; retain the remote item. |

Use asynchronous commands, cancellation and progress messages. A network delay must not freeze Edit System, Edit Component, Edit Design, Analysis, or the main project window.

### Suggested entry points

- OOSEM and WBS: create follow-up tasks and review events.
- Requirements: tasks, review notes, and stable references to the requirement ID.
- Systems/components/designs: design decisions, fabrication tasks and inspection scheduling.
- Analysis: review tasks, selected plots, and summaries linked to the analysis/run ID.
- Tests/verification: schedule execution and link review notes; leave pass/fail under engineering control.
- Dashboard: upcoming events, overdue tasks, connection status and pending actions for the selected project.

Roll out the reusable panel in phases rather than changing every editor in the first commit.

## 5. Code architecture

The two repositories each contain a `DWM.Shared` project. Share the connector design and implementation in that layer, but deploy it within each self-contained repository. Maintain mirrored files with an explicit version/hash check; do not introduce a dependency on a sibling C: or F: checkout.

```mermaid
flowchart TD
    UI[WPF project and Linked Work views] --> App[Application integration service]
    App --> Store[SQLite mappings, cache and outbox]
    App --> Secrets[Windows-protected credential store]
    App --> Todoist[Todoist API adapter]
    App --> Calendar[Google Calendar API adapter]
    App --> Evernote[Evernote MCP adapter]
```

Proposed locations, relative to each repository root:

| Location | Responsibility |
| --- | --- |
| `DWM.Shared/Integrations/Abstractions/` | Provider-independent account, object-reference, task, event, note and result types. |
| `DWM.Shared/Integrations/Todoist/` | HTTP requests, pagination, task operations and provider error translation. |
| `DWM.Shared/Integrations/GoogleCalendar/` | Calendar SDK/API adapter and sync cursor handling. |
| `DWM.Shared/Integrations/Evernote/` | MCP transport, capability discovery and explicit tool calls. |
| `DWM.Shared/Integrations/Security/` | Credential-store abstraction and Windows implementation. |
| `PDQStudio/PDQStudio/Services/IntegrationStore.cs` | App-local SQLite schema, migrations and association queries. |
| `PDQStudio/PDQStudio/Services/ProjectIntegrationService.cs` | Resolve local objects, prepare previews, queue actions and coordinate adapters. |
| `PDQStudio/PDQStudio/Views/IntegrationsWindow.*` | Account connections and project destination selection. |
| `PDQStudio/PDQStudio/Views/LinkedWorkView.*` | Reusable linked task/event/note controls. |

The `PDQStudio` folder/namespace is inherited in both apps and should not be renamed as part of this work. Do not place remote account integrations inside the executable/COM availability-probe logic used for MATLAB and engineering tools.

Keep provider calls behind interfaces such as `ITaskProvider`, `ICalendarProvider`, `INoteProvider`, and `ISecretStore`. Inject an HTTP/MCP transport and clock so orchestration tests do not contact cloud accounts.

## 6. Persistence and object identity

Use dedicated tables in each existing application database, with additive, versioned migrations:

| Proposed table | Important fields |
| --- | --- |
| `IntegrationAccount` | Local account ID, app ID, provider, stable provider account ID, display name, credential reference, capabilities, connection state. |
| `ProjectIntegration` | Project ID, account ID, selected destination ID/type, enabled features, refresh preference and calendar ownership mode. |
| `ExternalItemLink` | Link ID, local object type/ID, project ID, account ID, remote item type/ID, container ID, URL, last-seen version and refresh timestamp. |
| `ExternalItemCache` | Account/item key, limited display fields, date/time information, remote version and deletion state. |
| `IntegrationOutbox` | Operation ID, account/destination, action, schema-versioned payload, dependency operation, state, attempts, next retry and last error. |
| `IntegrationSyncState` | Account/container/query identity, provider cursor, last completed sync and backoff state. |
| `IntegrationAudit` | Operation, local/remote IDs, outcome and timestamp; redact credentials and unnecessary note content. |

Identify an engineering object by `(AppId, ProjectId, ObjectType, ObjectId)`, not by its name or WBS code. Renaming a system or requirement must not create another cloud item. Include the account in every remote lookup because remote item IDs are not assumed unique across providers/accounts.

Enforce uniqueness of the same local-object/remote-item association. Permit a remote task or note to be deliberately linked to multiple engineering objects. A local object deletion should remove or archive its associations in the same local transaction; it must not cascade into cloud deletion.

Keep secrets out of these tables: `CredentialReference` is only an opaque lookup key. Store times in UTC with their source time zone and preserve date-only deadlines/all-day events as dates, not fabricated midnight timestamps.

JSON exports should contain versioned link metadata only, with no credentials and no recursively embedded engineering/cloud object graphs. Importing a project does not authorize its account connections; require the importing user to reconnect/remap accounts before enabling outbound operations.

## 7. Authentication and connection lifecycle

- Open provider login in the system browser; do not collect account passwords in WPF.
- Store tokens under Windows Credential Manager or DPAPI for the current Windows user, separated by application, provider and account.
- Use minimal permissions and show what each feature will access. Verify provider-specific scopes during the initial spike rather than guessing scope names.
- Implement expiration, rotated refresh tokens, revoked access, reconnect, cancellation and disconnect.
- Disconnect disables pending transmissions for that account and removes its local credentials. Retain local link metadata until the user chooses otherwise; revoke remote authorization when the provider supports it.
- Never commit personal tokens, client secrets, refresh tokens, or credential exports to GitHub. Public desktop client IDs may be configurable, but they are not a secure place to hide a secret.
- Ensure both accounts and project destinations remain explicit when switching between PD Quick and RocketSim.

## 8. Synchronization and failure handling

### First release

Run refresh manually and on opening the linked-work view, subject to a short cache lifetime. Remote writes happen only after the user submits a concrete preview. An explicit offline submission can enter the outbox after showing **Queued**, with a visible cancel action.

The application will not synchronize while it is closed. Always-on synchronization is a later service/host feature, not an implicit desktop capability.

### Later incremental refresh

Use Todoist's supported synchronization mechanism and Google Calendar cursors where appropriate. For Evernote, begin with explicit search/read refresh; add incremental behavior only if the connected service exposes a suitable supported capability. Use backoff with jitter and respect provider retry guidance.

Write local changes and outbox records transactionally. Send each operation with a durable correlation/idempotency key where the provider supports one. For an ambiguous create timeout, reconcile the remote result before retrying; if the provider cannot prove whether creation happened, show **Needs review** rather than blindly creating a second task or note.

Detect conflicts against the last synchronized version/snapshot. If the same mapped field changes remotely and locally, show both values and let the user keep one or cancel. Do not silently overwrite a remote note body or reapply a completed task's old status.

### Ownership and deletion rules

- A cloud item's deletion marks the link unavailable; it does not delete the associated requirement, model or test.
- Separate **Unlink locally** from **Delete remotely**. Defer remote deletion from the MVP; any later remote-delete command must identify the item and require confirmation.
- Keep remote completion separate from engineering verification.
- Bound downloaded content, attachments and error logs. Treat note bodies, task text, URLs and MCP results as untrusted data, never executable instructions.

## 9. Avoiding duplicate Todoist/calendar events

Todoist already offers Google Calendar integration. Give each project a visible scheduling mode. [Todoist Calendar integration](https://www.todoist.com/help/articles/use-the-calendar-integration-rCqwLCt3G).

| Mode | Task scheduling owner | Direct Calendar integration does |
| --- | --- | --- |
| Todoist-managed, recommended | Todoist's native calendar integration | Read the selected schedule and create distinct review/test events. Do not mirror those Todoist tasks again. |
| Application-managed, later option | PD Quick or RocketSim | Explicitly create/update a linked time-block event after the user disables overlapping native task sync. |

A Todoist deadline is not automatically a meeting or a reserved work interval. Require duration and start time when scheduling a work block. Do not invite attendees or send calendar update emails by default; make those choices explicit in the event preview.

## 10. Object links and mobile use

Reuse the existing `pdq://requirement/<id>` and `rocketsim://requirement/<id>` handlers for requirement links. Currently those handlers target requirements; supporting systems, components, analyses and tests requires a separate typed resolver and navigation extension with tests.

Remote tasks/notes should also carry readable app, project, object type and stable-ID text. This remains useful on an iPad, where the Windows URI handler may not be available. Open the cloud task/note/event normally on mobile; using the Windows application from an iPad still requires remote desktop access.

Do not put access tokens, private local file paths, or automatic file-upload commands inside cloud descriptions. Attach only files explicitly selected in the preview. Large CAD models and raw simulation data remain local unless separately selected for transfer.

## 11. Delivery phases and acceptance gates

| Phase | Deliverables | Acceptance gate |
| --- | --- | --- |
| A. Feasibility and provider setup | OAuth/client registration checks, Evernote MCP spike, DTOs, account identity and scope matrix. | Each provider can authorize and list one selected destination in a test account; SDK licenses and .NET 10 support recorded. |
| B. Shared foundation | Connection manager, protected secrets, schema migrations, project destination selection, provider interfaces and basic audit. | Restart preserves account references; secrets never appear in JSON/logs; one app cannot resolve another app's local objects. |
| C. Todoist MVP | Create/link/open/refresh tasks on a project and one engineering-object editor; dates and status shown. | A task is created once, survives application restart and object rename, and completion does not verify the object. |
| D. Calendar MVP | Schedule/link/open events and show upcoming events; time zones, all-day dates and reminders; explicit ownership mode. | Event times match on desktop and mobile, no duplicate Todoist events are produced, and no attendee notification is sent unintentionally. |
| E. Evernote MVP | Link/search/read notes, create decision records and save selected analysis summaries; selected small attachments after basic notes pass. | Correct notebook/account is used; unsupported tools are disabled; note text cannot trigger other actions. |
| F. Reliable synchronization | Outbox, retry/reconciliation, cursor recovery, conflict handling and visible queue. | Crash/restart and ambiguous timeouts do not duplicate cloud items; offline changes remain visible and cancelable. |
| G. Wider app integration | Reuse Linked Work across remaining OOSEM/WBS, systems, components, designs, analyses and test editors; dashboard summary. | Same behavior in both applications, with independent app identities and no cross-app engineering feature leakage. |
| H. Release and documentation | User guide, connection diagnostics, migration/rollback instructions and dependency/offline-feed updates. | A fresh clone builds; clean-account smoke tests pass; disconnect/reconnect and existing-project migration are verified. |

A-D deliver useful task and scheduling functionality before note automation is complete. Evernote's feasibility spike belongs in A so beta limitations are discovered early, even though the main feature delivery is E.

Implement each phase as reviewable commits/PRs in both repositories. Compare corresponding shared source files, then test each app's composition separately. Update offline package feeds if new dependencies are adopted. Keep provider registrations and test-account setup outside source control.

## 12. Verification plan

### Automated tests

- Adapter contract tests for paging, missing optional fields, rate limits, unauthorized responses, cancelled calls, and malformed payloads using recorded/redacted fixtures or fakes.
- Store/migration tests against old app databases, shared-object links, rename/reopen, local deletion and JSON export/import.
- Outbox tests for crash after remote creation but before local acknowledgment, duplicate clicks, dependency ordering and cancelled queued actions.
- Account isolation and protocol tests with PD Quick and RocketSim open together.
- Calendar tests for daylight-saving transitions, recurring-event instances, date-only deadlines, all-day end-date semantics, and expired sync tokens.
- Conflict tests for simultaneous local/cloud edits, remote deletion, and changed notebook/calendar permissions.
- Evernote capability tests for unavailable edit/upload tools, large attachments, missing note access, and adversarial note content.
- UI/view-model tests for selection, enablement, preview payloads, progress, cancellation and background-thread handling.

### Live acceptance tests

Use explicitly designated test destinations and one disposable engineering fixture per app. In each app:

1. Connect each account through the browser and select its test destination.
2. Create and link one task, event and note; open each in its provider UI.
3. Change remote status/time/content, refresh, and verify the correct local display.
4. Rename the local object, restart the app, and verify the same remote items remain linked.
5. Disconnect, reconnect, and confirm no duplicate items or unwanted queued writes.
6. Simulate offline operation and a lost create response; verify pending/review states.
7. Verify an expired calendar cursor and an unavailable Evernote capability produce recoverable behavior.
8. Open both apps together and follow requirement links to the correct database.
9. Review results on an iPad using provider apps/websites; test the readable object reference when a Windows URI cannot open.
10. Confirm task completion has not changed requirement verification or analysis pass/fail.

Record provider account type, granted scopes, adapter version, test result and remaining limitations. Live tests must not operate on unrelated calendars, tasks, notes, attendees or project data.

## 13. Release safeguards and deferred work

Use per-provider feature flags. An unavailable provider must not stop normal engineering work. Back up databases before the first schema migration; disabling integrations must leave existing engineering data readable. Start with additive tables and avoid automatic remote deletion, which simplifies rollback.

Defer always-on hosting, webhook receivers, automatic meeting invitations, autonomous task generation, bulk bidirectional note editing, full Evernote task management, and advanced resource scheduling until the MVP and conflict rules are proven.

Before broad release, settle the provider registration owner, the exact OAuth/public-client flows, account-plan restrictions, attachment limits, and any cloud-host requirement. These are implementation gates, not reasons to delay the file-based/local application work.

## 14. Definition of done

- Both applications provide the planned connection and project-linking experience.
- Users can create/link/open/refresh a task, event and note for supported objects.
- Stable IDs, account isolation, protected credentials, retries and conflict handling pass the specified tests.
- Todoist/calendar ownership prevents duplicate scheduling.
- Engineering evidence remains independent of productivity-item status.
- Existing databases, offline builds and core workflows continue to function.
- Documentation identifies implemented features, provider limitations, and deferred work accurately.
- No credentials or personal cloud-content caches are included in either GitHub repository.

## Official references

Provider capabilities were reviewed on October 25, 2026. Recheck authentication details, limits and beta capabilities at implementation time.

- [Todoist developer platform](https://developer.todoist.com/)
- [Todoist API v1](https://developer.todoist.com/api/v1/)
- [Todoist Calendar integration](https://www.todoist.com/help/articles/use-the-calendar-integration-rCqwLCt3G)
- [Google desktop OAuth](https://developers.google.com/identity/protocols/oauth2/native-app)
- [Google OAuth consent configuration](https://developers.google.com/workspace/guides/configure-oauth-consent)
- [Google Calendar event creation](https://developers.google.com/workspace/calendar/api/guides/create-events)
- [Google Calendar incremental synchronization](https://developers.google.com/workspace/calendar/api/guides/sync)
- [Google Calendar push notifications](https://developers.google.com/workspace/calendar/api/guides/push)
- [Evernote MCP quickstart](https://dev.evernote.com/mcp/quickstart)
- [Evernote MCP authentication](https://dev.evernote.com/mcp/authentication)
- [Evernote MCP tools](https://dev.evernote.com/mcp/tools)
- [Evernote MCP limitations](https://dev.evernote.com/mcp/limitations)
