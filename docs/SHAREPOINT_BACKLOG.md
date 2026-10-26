# SharePoint backlog in PD Quick and RocketSim

The F: drive versions include a direct Microsoft Graph adapter. Power Automate is not required. Each app can browse a selected SharePoint site's lists, create or link backlog items to engineering objects, publish an item to Todoist, and explicitly refresh its completion status back to SharePoint.

## Microsoft 365 setup

Use a Microsoft 365 work or school account with SharePoint Online. Personal Microsoft accounts and on-premises SharePoint are not supported by this adapter.

1. In Microsoft Entra, register a single-tenant application. Record its **Directory (tenant) ID** and **Application (client) ID**.
2. Add the **Mobile and desktop applications** platform and the redirect URI `http://localhost`. This is a public desktop client using the system browser and PKCE. Do not create a client secret for it.
3. Add Microsoft Graph **delegated** permissions `User.Read` and `Sites.Selected`, and obtain the required administrator consent.
4. Have a SharePoint administrator grant that application's ID the **write** role on the chosen site. Consent to Sites.Selected alone does not grant access to any site. The signed-in user must also be allowed to access and edit that list. Preparing columns additionally needs that user's list-management rights; the adapter never requests broader permissions automatically.
5. Create an ordinary **blank list** in SharePoint, such as Engineering Backlog, with the standard Title column. The app prepares columns on an existing list; it does not create sites or lists. Document libraries are excluded from the picker.

Microsoft documents the consent and explicit site grant separately in [Selected permissions overview](https://learn.microsoft.com/en-us/graph/permissions-selected-overview). An administrator can make the site grant using the [site permissions API](https://learn.microsoft.com/en-us/graph/api/site-post-permissions?view=graph-rest-1.0), with an appropriately privileged administrative tool. Do not put administrative credentials in either app.

## Connect and prepare a list

1. Open **Integrations…**, select **SharePoint**, and click **Connect…**.
2. Enter the tenant ID, client ID, and site URL, for example `https://contoso.sharepoint.com/sites/Engineering`. Use a site URL rather than a list, document, or sharing URL.
3. Click **Sign in…** and finish Microsoft authorization in your normal browser. The connection verifies the signed-in user and site. Account settings and the MSAL token cache are protected in Windows Credential Manager.
4. Open a project and its **Linked Work / Integrations…** window. Select SharePoint and the connected account, then **Load destinations**. Select the backlog list and **Save destination**.
5. Click **Prepare backlog columns…** and review the confirmation. Missing columns are added. An incompatible existing column causes a visible error; existing definitions and values are not replaced. After a partial preparation failure, correct the permission or schema problem and run it again.

Each app has separate credentials, destinations, local links, and pending actions. Connect explicitly in each app, even when using the same Microsoft account and site.

## Create or link backlog items

Select an engineering object and click **Create…**. Review the title, description, optional date-only due date, status, priority, account, and list. Choose **Create and link**, or **Queue locally** to defer transmission. **Search** and **Link selected** associate an existing list item with the selected engineering object.

The standard **Refresh linked items** action reads the item's current title, status, date, URL, and version. **Open** checks that the URL belongs to the connected SharePoint tenant. **Unlink** removes the local association after confirmation and retains the cloud item.

This adapter is for backlog creation, linking, and explicit status updates. Edit the backlog's title, description, priority, or schedule in SharePoint; there is no general cloud-item editor or automatic two-way field mirroring.

## Publish to Todoist

First connect Todoist in Integrations, then select and **Save destination** for its project in the engineering project's Linked Work window.

1. Select SharePoint as the provider and select a **linked SharePoint item** in Linked Work.
2. Click **Publish to Todoist…**. Review the source content and choose the Todoist account and saved project destination.
3. Click **Publish / finish linking**. The app creates a task with the source title, description, source link, engineering reference, and optional due date. It records the Todoist ID and URL back on the SharePoint item. An already recorded task is reused rather than recreated.
4. Later select that item and click **Refresh Todoist backlog status**. A completed Todoist task sets SharePoint Status to **Done**. If that task is active again while the backlog says Done, the status becomes **Ready**. Other active states, such as Blocked or In Progress, are retained.

Completion refresh changes only the task-link fields and the stated status rule. It does not verify a requirement, pass an analysis, change a test result, or create a calendar event. Refresh is manual, and nothing runs while the application is closed.

## Interrupted requests and conflicting edits

SharePoint item creation uses an indexed, unique `PDQOperationId`, with a lookup before creation and duplicate-conflict recovery. Todoist publication has a durable local outbox and a conditional cloud `TodoistPublicationId` claim taken before creating the task. This also prevents the other app from publishing the same backlog item concurrently.

SharePoint writes use the item's version with `If-Match`. If somebody edits it during the operation, refresh and review the latest item rather than overwriting it. A successful Todoist create followed by a failed SharePoint update retains the task result locally; **Publish / finish linking** can complete the link without creating another task.

If the create response is lost, the pending action becomes **Needs review** (or remains **Sending** after an abrupt exit). The app does not automatically replay it. Select Todoist, load the same project, search for the actual task, select the pending operation, and use **Reconcile with search result**. Then return to the linked SharePoint item and publish again to finish the link.

A cloud publication claim is never automatically expired or stolen. If another app owns it, resolve that app's pending publication first. If its local database has been lost, inspect Todoist and the SharePoint task-link fields before an administrator manually repairs the claim. Clearing a claim without checking the existing task can produce duplicates. Local links, outbox records, and publication records should be included in database backups.

## List columns and storage

| Columns | Purpose |
| --- | --- |
| Title | Standard list column; backlog title |
| Description | Plain multiline description |
| Status | Backlog, Ready, In Progress, Blocked, Done |
| Priority | Low, Normal, High, Critical |
| DueDate | Optional date-only deadline |
| PDQApp, PDQProjectId, PDQObjectType, PDQObjectId | Stable engineering reference |
| PDQOperationId | Unique, indexed item-create operation ID |
| TodoistTaskId, TodoistTaskUrl | Published task identity and link |
| TodoistPublicationId | Conditional claim for one publication across apps |

Local schema version 2 adds `SharePointTodoistPublication` alongside the existing integration tables. It does not change engineering tables or put secrets in project JSON. No Power Automate subscription, server, webhook endpoint, or background scheduler is required.

## Verification and deployment

Both WPF applications build. In each app, 69 focused integration tests pass, including fake Graph/Todoist requests for schema checks, cross-site rejection, version conflicts, duplicate prevention, interrupted creates, recovery, and completion refresh. The broader non-live regression suites also passed: 819 tests in PD Quick and 803 in RocketSim. The connection, creation, and publication dialogs were rendered offline for layout checks. The authentication dependency restored from the bundled vendor feed with a fresh package cache.

Microsoft sign-in, site consent, column preparation, and actual cloud writes have **not** been exercised against your tenant. Complete those acceptance checks with a test list and Todoist project after the administrator setup. No live account was connected or changed during implementation.

The running app instances were left alone. Updated verification builds are at:

- `F:\PDQuick\artifacts\sharepoint-build\PD Quick.exe`
- `F:\RocketSim\artifacts\sharepoint-build\RocketSim.exe`

Save your work and close the old instance before starting the corresponding updated build. Normal shortcuts still use their existing output until a normal build is made after closing the app. Development source is maintained in the F: drive working copies; use Git history to identify the published revision.

The official `Microsoft.Identity.Client` 4.91.1 and `Microsoft.IdentityModel.Abstractions` 8.14.0 packages (MIT) are included in the repository's local vendor NuGet source. Microsoft Graph calls use HTTPS, bounded responses, timeouts, and cancellation. See also [Linked Work guide](PRODUCTIVITY_INTEGRATIONS.md) and [Graph list-item updates](https://learn.microsoft.com/en-us/graph/api/listitem-update?view=graph-rest-1.0).
