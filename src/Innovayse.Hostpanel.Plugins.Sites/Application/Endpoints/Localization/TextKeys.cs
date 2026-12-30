namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

/// <summary>The keys of the <see cref="Texts"/> sentences the admin and chat routes answer with.</summary>
internal static class TextKeys
{
    /// <summary>The overview's status word when both services answer.</summary>
    public const string AdminStatusConnected = "admin.statusConnected";

    /// <summary>The overview's status word when the plugin cannot use its services.</summary>
    public const string AdminStatusNotConnected = "admin.statusNotConnected";

    /// <summary>The status line of a plugin whose services both answer.</summary>
    public const string StatusConnected = "status.connected";

    /// <summary>The status line of a setting that is missing or invalid; takes the setting's name as <c>{0}</c>.</summary>
    public const string StatusSettings = "status.settings";

    /// <summary>The status line of a service that refuses the plugin's key; takes the service's name as <c>{0}</c>.</summary>
    public const string StatusRefused = "status.refused";

    /// <summary>The status line of a service that does not answer; takes the service's name as <c>{0}</c>.</summary>
    public const string StatusUnreachable = "status.unreachable";

    /// <summary>The status line of a service that answers with an error; takes the service's name as <c>{0}</c>.</summary>
    public const string StatusFailed = "status.failed";

    /// <summary>The name of the site service in a status line.</summary>
    public const string StatusServiceSites = "status.serviceSites";

    /// <summary>The name of the AI service in a status line.</summary>
    public const string StatusServiceAi = "status.serviceAi";

    /// <summary>The plugin version shown when the assembly carries no informational version.</summary>
    public const string AdminVersionUnknown = "admin.versionUnknown";

    /// <summary>The admin rollback of a site with no earlier live version to go back to.</summary>
    public const string AdminRollbackNothing = "admin.rollbackNothing";

    /// <summary>The admin rollback of a live site that moved on from the version the page showed.</summary>
    public const string AdminRollbackStale = "admin.rollbackStale";

    /// <summary>The admin rollback that started.</summary>
    public const string AdminRollbackStarted = "admin.rollbackStarted";

    /// <summary>The state of a client the site builder is open for.</summary>
    public const string AdminAccessOpen = "admin.accessOpen";

    /// <summary>The state of a client the site builder is closed for.</summary>
    public const string AdminAccessClosed = "admin.accessClosed";

    /// <summary>The state of a client whose access the site service did not tell.</summary>
    public const string AdminAccessUnknown = "admin.accessUnknown";

    /// <summary>The site builder was opened for the client.</summary>
    public const string AdminAccessAllowed = "admin.accessAllowed";

    /// <summary>The site builder was closed for the client.</summary>
    public const string AdminAccessRemoved = "admin.accessRemoved";

    /// <summary>The move of a site whose domain and stage domain already match the hosting service.</summary>
    public const string ResyncNothing = "resync.nothing";

    /// <summary>The move of a site to the hosting service's current domain; <c>{0}</c> is the domain.</summary>
    public const string ResyncDone = "resync.done";

    /// <summary>The restore that names no version.</summary>
    public const string RestoreNumber = "restore.number";

    /// <summary>The restore that started; <c>{0}</c> is the version.</summary>
    public const string RestoreStarted = "restore.started";

    /// <summary>The restore of a version that cannot be put on the preview.</summary>
    public const string RestoreNotReady = "restore.notReady";

    /// <summary>A chat message that is missing, empty or longer than the limit; takes the limit as <c>{0}</c>.</summary>
    public const string ChatBadMessage = "chat.badMessage";

    /// <summary>The hosting is suspended, so the site builder is unavailable.</summary>
    public const string SiteSuspended = "site.suspended";

    /// <summary>The site builder cannot be reached right now.</summary>
    public const string SiteUnavailable = "site.unavailable";

    /// <summary>The owner is not on the site service's launch allow-list: the builder is not open for the account yet.</summary>
    public const string SiteLaunchForbidden = "site.launchForbidden";

    /// <summary>The service already has its site.</summary>
    public const string CreateExists = "create.exists";

    /// <summary>The create call carries no usable site name and address name.</summary>
    public const string CreateBadBody = "create.badBody";

    /// <summary>The site name is empty or too long; takes the limit as <c>{0}</c>.</summary>
    public const string CreateBadName = "create.badName";

    /// <summary>The address name is not a valid slug.</summary>
    public const string CreateBadSlug = "create.badSlug";

    /// <summary>The address name is taken.</summary>
    public const string CreateSlugTaken = "create.slugTaken";

    /// <summary>The hosting account already serves another site.</summary>
    public const string CreateTargetShared = "create.targetShared";

    /// <summary>The site was created.</summary>
    public const string CreateDone = "create.done";

    /// <summary>The hosting service has no domain to serve the site on.</summary>
    public const string CreateNoDomain = "create.noDomain";

    /// <summary>The hosting cannot take the site: the host offers no hosting access, or the service lacks SSH, websites or databases.</summary>
    public const string CreateNoHosting = "create.noHosting";

    /// <summary>The hosting offers no PHP version the sites run on; takes the oldest one as <c>{0}</c>.</summary>
    public const string CreateNoPhp = "create.noPhp";

    /// <summary>The host refused: the service is not set up for AI sites.</summary>
    public const string CreateHostNotAllowed = "create.hostNotAllowed";

    /// <summary>The host refused: the service is not the caller's.</summary>
    public const string CreateHostNotFound = "create.hostNotFound";

    /// <summary>The host refused: the service cannot take the change now.</summary>
    public const string CreateHostUnavailable = "create.hostUnavailable";

    /// <summary>The host refused: the service holds as many SSH keys or databases as allowed.</summary>
    public const string CreateHostLimitReached = "create.hostLimitReached";

    /// <summary>The host did not answer; try again later.</summary>
    public const string CreateHostServerUnavailable = "create.hostServerUnavailable";

    /// <summary>The host refused: it cannot accept the website as asked.</summary>
    public const string CreateHostInvalid = "create.hostInvalid";

    /// <summary>The host refused: the address already belongs to another website of the account.</summary>
    public const string CreateHostConflict = "create.hostConflict";

    /// <summary>The preview cannot be opened yet: the site has no preview address.</summary>
    public const string PreviewNotReady = "preview.notReady";

    /// <summary>The site's admin opens only once the site is published.</summary>
    public const string SiteAdminNotLive = "siteAdmin.notLive";

    /// <summary>The client has no email address the site could know the owner by.</summary>
    public const string SiteAdminNoEmail = "siteAdmin.noEmail";

    /// <summary>The site is an application of its own, so there is no admin of ours to open.</summary>
    public const string SiteAdminUnsupported = "siteAdmin.unsupported";

    /// <summary>A chat message for a service that has no site yet.</summary>
    public const string ChatNoSite = "chat.noSite";

    /// <summary>The conversation was reset.</summary>
    public const string ChatReset = "chat.reset";

    /// <summary>The AI still works on the last message, which the chat was cut off from.</summary>
    public const string ChatStillWorking = "chat.stillWorking";

    /// <summary>The AI is looking for what it needs among the site's files and blocks.</summary>
    public const string ToolSearching = "tool.searching";

    /// <summary>The AI is adding a picture to the site.</summary>
    public const string ToolPicture = "tool.picture";

    /// <summary>The AI is reading the site.</summary>
    public const string ToolReading = "tool.reading";

    /// <summary>The AI is writing the site's files.</summary>
    public const string ToolWriting = "tool.writing";

    /// <summary>The AI is saving a version.</summary>
    public const string ToolSaving = "tool.saving";

    /// <summary>The AI is checking a version.</summary>
    public const string ToolChecking = "tool.checking";

    /// <summary>The AI is putting a version on the preview address.</summary>
    public const string ToolDeploying = "tool.deploying";

    /// <summary>The AI is working on the site, for a tool with no friendly name.</summary>
    public const string ToolWorking = "tool.working";

    /// <summary>A step of the AI failed.</summary>
    public const string ToolFailed = "tool.failed";

    /// <summary>The next message starts a new conversation.</summary>
    public const string ChatNewConversationNext = "chat.newConversationNext";

    /// <summary>The client's AI account is out of credits.</summary>
    public const string ChatNoCredits = "chat.noCredits";

    /// <summary>The owner's sites are paused.</summary>
    public const string ChatPaused = "chat.paused";

    /// <summary>Too many messages; try again shortly.</summary>
    public const string ChatRateLimited = "chat.rateLimited";

    /// <summary>The AI stopped part way, for the credits left do not cover its next step.</summary>
    public const string ChatCreditsShort = "chat.creditsShort";

    /// <summary>One turn at a time.</summary>
    public const string ChatOneAtATime = "chat.oneAtATime";

    /// <summary>The AI is unavailable.</summary>
    public const string ChatUnavailable = "chat.unavailable";

    /// <summary>The AI took too long.</summary>
    public const string ChatTimeout = "chat.timeout";

    /// <summary>A problem on our side that we are fixing.</summary>
    public const string ChatAdminIssue = "chat.adminIssue";

    /// <summary>The turn failed.</summary>
    public const string ChatFailed = "chat.failed";

    /// <summary>The status of a site whose creation is begun and not finished.</summary>
    public const string SiteSettingUp = "site.state.settingUp";

    /// <summary>The progress of a creation under way: the step being done and how many there are.</summary>
    public const string CreateProgress = "create.progress";

    /// <summary>The finish button, with the step it goes on from and how many there are.</summary>
    public const string CreateFinishStep = "create.finishStep";

    /// <summary>The sentence <c>state.none</c>.</summary>
    public const string StateNone = "state.none";

    /// <summary>The site status on a service that holds no AI site, such as the hosting account a site deploys to.</summary>
    public const string SiteElsewhere = "site.elsewhere";

    /// <summary>The sentence <c>state.live</c>.</summary>
    public const string StateLive = "state.live";

    /// <summary>The sentence <c>state.noLive</c>.</summary>
    public const string StateNoLive = "state.noLive";

    /// <summary>The sentence <c>state.ready</c>.</summary>
    public const string StateReady = "state.ready";

    /// <summary>The publish button with the version it publishes.</summary>
    public const string StatePublish = "state.publish";

    /// <summary>The redeploy button with the live version it deploys again.</summary>
    public const string StateRedeploy = "state.redeploy";

    /// <summary>The note over the live site.</summary>
    public const string NoteLive = "note.live";

    /// <summary>The sentence over the frame of the live site's admin.</summary>
    public const string NoteAdmin = "note.admin";

    /// <summary>The sentence over the frame of the private preview's admin.</summary>
    public const string NoteAdminPreview = "note.adminPreview";

    /// <summary>What a turn charged.</summary>
    public const string ResultCharged = "result.charged";

    /// <summary>The card's button that sends the message again.</summary>
    public const string ResultRetry = "result.retry";

    /// <summary>How many checks of a version passed.</summary>
    public const string ChecksSummary = "checks.summary";

    /// <summary>The sentence <c>undo.nothing</c>.</summary>
    public const string UndoNothing = "undo.nothing";

    /// <summary>The sentence <c>undo.stale</c>.</summary>
    public const string UndoStale = "undo.stale";

    /// <summary>The sentence <c>undo.started</c>.</summary>
    public const string UndoStarted = "undo.started";

    /// <summary>The sentence <c>result.reason.siteData</c>.</summary>
    public const string ReasonSiteData = "result.reason.siteData";

    /// <summary>The sentence <c>result.reason.code</c>.</summary>
    public const string ReasonCode = "result.reason.code";

    /// <summary>The sentence <c>result.reason.tests</c>.</summary>
    public const string ReasonTests = "result.reason.tests";

    /// <summary>The sentence <c>result.reason.policy</c>.</summary>
    public const string ReasonPolicy = "result.reason.policy";

    /// <summary>The sentence <c>result.reason.other</c>.</summary>
    public const string ReasonOther = "result.reason.other";

    /// <summary>The sentence <c>result.unchanged</c>.</summary>
    public const string ResultUnchanged = "result.unchanged";

    /// <summary>The sentence <c>result.failedTitle</c>.</summary>
    public const string ResultFailedTitle = "result.failedTitle";

    /// <summary>The sentence <c>result.pendingTitle</c>.</summary>
    public const string ResultPendingTitle = "result.pendingTitle";

    /// <summary>The sentence <c>result.pendingText</c>.</summary>
    public const string ResultPendingText = "result.pendingText";

    /// <summary>The sentence <c>result.noLive</c>.</summary>
    public const string ResultNoLive = "result.noLive";

    /// <summary>The sentence <c>result.stillLive</c>.</summary>
    public const string ResultStillLive = "result.stillLive";

    /// <summary>The sentence <c>result.readyTitle</c>.</summary>
    public const string ResultReadyTitle = "result.readyTitle";

    /// <summary>The sentence <c>result.unknownTitle</c>.</summary>
    public const string ResultUnknownTitle = "result.unknownTitle";

    /// <summary>The sentence <c>result.unknownText</c>.</summary>
    public const string ResultUnknownText = "result.unknownText";

    /// <summary>The sentence <c>result.publishConfirm</c>.</summary>
    public const string ResultPublishConfirm = "result.publishConfirm";

    /// <summary>The sentence <c>result.undo</c>.</summary>
    public const string ResultUndo = "result.undo";

    /// <summary>The sentence <c>result.undoConfirm</c>.</summary>
    public const string ResultUndoConfirm = "result.undoConfirm";

    /// <summary>The sentence <c>tool.checksFailed</c>.</summary>
    public const string ToolChecksFailed = "tool.checksFailed";

    /// <summary>The sentence <c>tool.deployFailed</c>.</summary>
    public const string ToolDeployFailed = "tool.deployFailed";

    /// <summary>The sentence <c>tool.searchingDone</c>.</summary>
    public const string ToolSearchingDone = "tool.searchingDone";

    /// <summary>The sentence <c>tool.pictureDone</c>.</summary>
    public const string ToolPictureDone = "tool.pictureDone";

    /// <summary>The sentence <c>tool.readingDone</c>.</summary>
    public const string ToolReadingDone = "tool.readingDone";

    /// <summary>The sentence <c>tool.writingDone</c>.</summary>
    public const string ToolWritingDone = "tool.writingDone";

    /// <summary>The sentence <c>tool.savingDone</c>.</summary>
    public const string ToolSavingDone = "tool.savingDone";

    /// <summary>The sentence <c>tool.checkingDone</c>.</summary>
    public const string ToolCheckingDone = "tool.checkingDone";

    /// <summary>The sentence <c>tool.deployingDone</c>.</summary>
    public const string ToolDeployingDone = "tool.deployingDone";

    /// <summary>The sentence <c>tool.workingDone</c>.</summary>
    public const string ToolWorkingDone = "tool.workingDone";

    /// <summary>A selection that is not exactly <c>{ releaseId, ids }</c> with well-formed ids, at most <c>{0}</c> of them.</summary>
    public const string SelectionBad = "selection.bad";

    /// <summary>A selection made on a release that is no longer on the preview.</summary>
    public const string SelectionStale = "selection.stale";

    /// <summary>A selection naming an element the release on the preview does not have.</summary>
    public const string SelectionUnknown = "selection.unknown";

    /// <summary>The selected elements cannot be checked: the site service did not answer with the release's elements.</summary>
    public const string SelectionUnavailable = "selection.unavailable";

    /// <summary>A selection made on a version the site's code has already moved past, so it cannot confine a turn.</summary>
    public const string SelectionBaseMoved = "selection.baseMoved";

    /// <summary>The word for a text element on a selection chip.</summary>
    public const string SelectionText = "selection.text";

    /// <summary>The kind of a chip of a whole section.</summary>
    public const string SelectionSection = "selection.section";

    /// <summary>The word for an image element on a selection chip.</summary>
    public const string SelectionImage = "selection.image";

    /// <summary>A version the site service refused because it changed more than the selected elements.</summary>
    public const string ReasonScope = "result.reason.scope";

    /// <summary>The AI cannot be used now, for a reason only the operator can fix.</summary>
    public const string ChatSupport = "chat.support";

    /// <summary>A balance that cannot be read now.</summary>
    public const string CreditsUnreadable = "credits.unreadable";

    /// <summary>A pack on sale whose name does not state its credits; takes the name, the credits, the price and the currency.</summary>
    public const string CreditsPack = "credits.pack";

    /// <summary>The panel was never connected, or was disconnected.</summary>
    public const string ConnectionNone = "connection.none";

    /// <summary>A device session waits for approval.</summary>
    public const string ConnectionPending = "connection.pending";

    /// <summary>The panel is connected.</summary>
    public const string ConnectionConnected = "connection.connected";

    /// <summary>The connection was denied.</summary>
    public const string ConnectionDenied = "connection.denied";

    /// <summary>The code expired.</summary>
    public const string ConnectionExpired = "connection.expired";

    /// <summary>The badge when the approved account is another one and unused credits wait for a confirmation.</summary>
    public const string ConnectionSwitchHeld = "connection.switchHeld";

    /// <summary>Why a refund of a credit pack is capped, written to the notes of the refund.</summary>
    public const string RefundUsedCredits = "refund.usedCredits";

    /// <summary>The badge when the account's prefix is not the one the sites were made under.</summary>
    public const string ConnectionPrefixMismatch = "connection.prefixMismatch";

    /// <summary>The account's prefix is not the sites' one; takes the account's prefix and the sites' prefix.</summary>
    public const string ConnectionPrefixConflict = "connection.prefixConflict";

    /// <summary>What to do with the code; takes the code.</summary>
    public const string ConnectionApproveCode = "connection.approveCode";

    /// <summary>The client portal URL is needed to name the panel.</summary>
    public const string ConnectionNoPortalUrl = "connection.noPortalUrl";

    /// <summary>The AI service answered something the plugin cannot use.</summary>
    public const string ConnectionUnreadable = "connection.unreadable";

    /// <summary>The panel was disconnected.</summary>
    public const string ConnectionDisconnected = "connection.disconnected";

    /// <summary>The panel was disconnected, but a pack could not be taken off sale.</summary>
    public const string ConnectionDisconnectedPacksShown = "connection.disconnectedPacksShown";

    /// <summary>A switch with no approval waiting for it.</summary>
    public const string ConnectionNothingToSwitch = "connection.nothingToSwitch";

    /// <summary>A pack that goes on sale once the panel is connected.</summary>
    public const string PackWaiting = "pack.waiting";

    /// <summary>A pack was saved and goes on sale once connected.</summary>
    public const string PackSavedWaiting = "pack.savedWaiting";

    /// <summary>A pack clients can buy.</summary>
    public const string PackOnSale = "pack.onSale";

    /// <summary>A pack clients cannot buy.</summary>
    public const string PackHidden = "pack.hidden";

    /// <summary>A pack form that does not describe a pack.</summary>
    public const string PackBad = "pack.bad";

    /// <summary>A client the owner knows by number only; takes the number.</summary>
    public const string ClientNumbered = "client.numbered";

    /// <summary>More packs on sale than the client view holds; takes the most.</summary>
    public const string PackTooMany = "pack.tooMany";

    /// <summary>A pack the host did not save.</summary>
    public const string PackRefused = "pack.refused";

    /// <summary>A pack was saved.</summary>
    public const string PackSaved = "pack.saved";

    /// <summary>A pack was removed.</summary>
    public const string PackRemoved = "pack.removed";

    /// <summary>A pack that does not exist.</summary>
    public const string PackUnknown = "pack.unknown";

    /// <summary>A host that cannot sell.</summary>
    public const string PackUnsupported = "pack.unsupported";

    /// <summary>A welcome gift or threshold that is not a count; takes the largest.</summary>
    public const string SellingBad = "selling.bad";

    /// <summary>The settings were saved.</summary>
    public const string SellingSaved = "selling.saved";

    /// <summary>A new site before the panel was ever connected.</summary>
    public const string CreateUnavailable = "create.unavailable";
}
