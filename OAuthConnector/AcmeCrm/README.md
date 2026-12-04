# Acme CRM

A connector Node for an OAuth-protected REST API, with bulk operations. It shows everything a Connection can do: OAuth sign-in, a connection test, acquiring metadata, and refreshing tokens safely while several Workflows share the Connection.

**Acme CRM is made up.** Its URLs end in `.example`, so the Node cannot sign in to anything as it stands. Use it as a template: replace the URLs and field names in [`AcmeCrmConstants.cs`](AcmeCrmConstants.cs) and the payloads in [`AcmeCrmClient.cs`](AcmeCrmClient.cs) with your provider's, and adjust the Connection properties to match. The unit tests run the whole flow against a fake API.

## The Connection

| Property | Type | Set by | Description |
| --- | --- | --- | --- |
| `ClientId` | Ordinary | You | The client ID from your app registration. |
| `ClientSecret` | Masked | You | The client secret from your app registration. |
| `Scope` | Ordinary | You | The permissions to request. Defaults to `contacts.read contacts.write`. |
| `AccessToken` | Masked | Connect your Account | Renewed automatically when it expires. |
| `RefreshToken` | Masked | Connect your Account | Used to renew the access token. |
| `AccountName` | Ordinary | Acquire Metadata | The account the Connection signs in to. |
| `ContactFields` | Large | Acquire Metadata | The account's custom contact fields, used to build templates. |

The Connection's methods drive the buttons on the Connection screen. Save the Connection before using them.

| Button | Method | What it does |
| --- | --- | --- |
| **Connect your Account** | `GetOAuthUri`, then `GetOAuthConnectionPropertiesAsync` | Opens the provider's sign-in page, then exchanges the returned code for tokens. |
| **Acquire Metadata** | `AcquireMetadataAsync` | Reads the account name and custom fields and stores them on the Connection. Run it again when fields change. |
| **Test** | `TestAsync` | Makes a cheap authenticated request, refreshing the token if needed. |

Flowgear saves the properties these methods change. Large properties, such as `ContactFields`, are saved only by **Acquire Metadata**.

### Refreshing tokens safely

Acme CRM access tokens expire, and each refresh issues a new refresh token and invalidates the old one. Without coordination, two Workflows using the same Connection could refresh at the same time, and the second would fail because its refresh token had already been spent. The Connection prevents this with a lock.

The Connection has two `[FgDelegate]` properties that Flowgear fills in: `LockAndGetConnection` and `UnlockAndSetConnection`. When the API rejects the access token, [`AcmeCrmConnection.RefreshAccessTokenAsync`](AcmeCrmConnection.cs) locks the saved Connection and reads its current tokens. If another run has already refreshed them, it uses those tokens. Otherwise it refreshes and saves the new tokens. It always releases the lock, even if the refresh fails.

## Methods

Both Methods stream, so large data sets never need to fit in memory. Contacts are JSON objects, because each account can add its own custom fields. Both return `Response`, one row per item.

Each Method does its first real unit of work before it returns: List Contacts reads the first page, and Upsert Contacts sends the first batch. A bad Connection or a bad first record therefore fails the Step that received it, not the Step that first reads a result.

### List Contacts

| Parameter | Description |
| --- | --- |
| `Connection` | The Acme CRM Connection. |
| `ModifiedSince` | Optional. Only read contacts changed after this time, for incremental syncs. A time with no time zone is taken to be UTC. |

Returns `Response`, one row per contact, exactly as Acme CRM returns it. Later pages are read only as downstream Steps consume contacts.

Paging always ends. List Contacts stops with an error if Acme CRM returns more contacts than it asked for, returns the same page twice, or runs past 10,000 pages (one million contacts). Use `ModifiedSince` to read fewer contacts at a time.

### Upsert Contacts

| Parameter | Description |
| --- | --- |
| `Connection` | The Acme CRM Connection. |
| `MatchOn` | `Email` or `ExternalId`: the field that identifies an existing contact. |
| `Contacts` | The contacts to create or update. Each needs a value for the `MatchOn` field. |

Contacts are sent in batches of 100. Returns `Response`, one row per input contact in input order. Each row holds Acme CRM's own result fields (`id` and `created`, or `error`) plus an `Outcome` object:

| Field | Description |
| --- | --- |
| `Outcome.IsSuccess` | Whether the contact was saved. |
| `Outcome.Message` | `Contact created.`, `Contact updated.`, or why the contact was not saved. |
| `Outcome.Request` | A copy of the input contact that produced the row, so a later Step can see which contact failed. |

`Outcome` gives every row the same success flag and message, whatever the provider returns. It replaces any provider field with the same name.

How problems are handled:

* If the **first** contact is empty, has no match value, or is rejected by Acme CRM, the Step fails, so nothing else runs.
* After that, a contact that is empty, has no match value, or is rejected becomes a row with `Outcome.IsSuccess` false, and the contacts after it still run. A contact without a match value is never sent.
* A failed request, such as a lost network connection or a sign-in that can no longer be refreshed, fails the Step, because it affects every contact.
* If `Contacts` is not mapped, the Step fails with `Contacts was not provided.` An empty stream returns no rows and sends nothing.

### Templates

Each Method offers templates in the designer:

* **List Contacts**: *All contacts*, and *Contacts changed since a date*.
* **Upsert Contacts**: *Upsert contacts by email*, and *Upsert contacts by external ID*. Choosing one also sets `MatchOn`.

Templates describe the fields of each contact: the standard fields plus the custom fields that **Acquire Metadata** cached on the Connection. Without templates, the designer would know only that each contact is a JSON object. The Upsert Contacts templates also describe the result row, including `Outcome.Request`, which mirrors the input fields.

Scalar fields carry a sample value. Object and list fields carry only their child fields. Only `MatchOn` is preset; the *Contacts changed since a date* template shows a sample date but leaves `ModifiedSince` empty, so it reads every contact until you set one.

## What to look at

* [`AcmeCrmConnection.cs`](AcmeCrmConnection.cs): the Connection, its OAuth, test and metadata methods, and the token refresh.
* [`AcmeCrmClient.cs`](AcmeCrmClient.cs): the HTTP calls, the shared `HttpClient`, request timeouts, and the retry after a 401 response.
* [`AcmeCrmNode.cs`](AcmeCrmNode.cs): the two Methods, streaming, paging limits, batching and logging.
* [`UpsertOutcome.cs`](UpsertOutcome.cs): building each Upsert Contacts row and its `Outcome` object.
* [`AcmeCrmTemplates.cs`](AcmeCrmTemplates.cs): building templates from metadata.
* [`AcmeCrmConstants.cs`](AcmeCrmConstants.cs): every URL, wire name, limit and message. Start here when adapting the sample to a real API.

The tests replace the API with a fake HTTP handler. [`AcmeCrmTestConnection`](../AcmeCrm.Tests/AcmeCrmTestConnection.cs) overrides the Connection's `GetHttpClient` method, so the production Connection has no test-only members.

## The API it expects

If you adapt this sample, these are the calls to replace.

| Call | Purpose |
| --- | --- |
| `GET https://auth.acmecrm.example/oauth/authorize` | The sign-in page. |
| `POST https://auth.acmecrm.example/oauth/token` | Exchanges a code or refresh token for tokens. |
| `GET /v1/account` | The account name. Also used by the connection test. |
| `GET /v1/contact-fields` | Custom field definitions: `name`, `label` and `type`. |
| `GET /v1/contacts?limit=&modified_since=&cursor=` | A page of contacts, with `next_cursor`. |
| `POST /v1/contacts/batch-upsert` | Up to 100 contacts, with one result each in the same order. |

API paths are relative to `https://api.acmecrm.example`.
