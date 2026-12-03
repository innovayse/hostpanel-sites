using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;

/// <summary>
/// The sentences the plugin answers with, in the three languages the host speaks (English when the call names another).
/// A sentence never carries a key, an address, an owner reference or an upstream detail.
/// </summary>
internal static class Texts
{
    /// <summary>The language of a sentence nobody asked a language for, such as the host's status line.</summary>
    public const string DefaultLanguage = "en";

    /// <summary>Every sentence: English, Russian, Armenian.</summary>
    private static readonly Dictionary<string, Sentence> All = new(StringComparer.Ordinal)
    {
        ["status.connected"] = new("Connected to the site service and the AI service.", "Подключено к сервису сайтов и сервису ИИ.", "Միացված է կայքերի ծառայությանը և ԱԲ ծառայությանը։"),
        ["status.serviceSites"] = new("Site service", "Сервис сайтов", "Կայքերի ծառայություն"),
        ["status.serviceAi"] = new("AI service", "Сервис ИИ", "ԱԲ ծառայություն"),
        ["status.settings"] = new("Setting \"{0}\" is missing or invalid.", "Настройка «{0}» не задана или неверна.", "«{0}» կարգավորումը բացակայում է կամ սխալ է։"),
        ["status.refused"] = new("{0}: the key was refused.", "{0}: ключ не принят.", "{0}՝ բանալին մերժվել է։"),
        ["status.unreachable"] = new("{0}: not reachable.", "{0}: нет соединения.", "{0}՝ հասանելի չէ։"),
        ["status.failed"] = new("{0}: answered with an error.", "{0}: ответ с ошибкой.", "{0}՝ պատասխանել է սխալով։"),
        ["plugin.notConfigured"] = new("The site builder is not configured yet.", "Конструктор сайтов ещё не настроен.", "Կայքերի կառուցիչը դեռ կարգավորված չէ։"),
        ["site.notFound"] = new("No such site.", "Такого сайта нет.", "Այդպիսի կայք չկա։"),
        ["site.suspended"] = new("Your hosting is suspended; the AI site builder is available again once it is active.", "Ваш хостинг приостановлен; конструктор сайтов снова будет доступен, когда он станет активным.", "Ձեր հոսթինգը կասեցված է. ԱԲ կայքերի կառուցիչը կրկին հասանելի կլինի, երբ այն ակտիվ լինի։"),
        ["site.unavailable"] = new("The site builder is not available right now. Please try again shortly.", "Конструктор сайтов сейчас недоступен. Попробуйте чуть позже.", "Կայքերի կառուցիչը հիմա հասանելի չէ։ Խնդրում ենք փորձել քիչ անց։"),
        ["preview.notReady"] = new("The preview is not ready to open yet.", "Предпросмотр пока нельзя открыть.", "Նախադիտումը դեռ հնարավոր չէ բացել։"),
        ["create.badBody"] = new("Send a site name and an address name.", "Укажите название сайта и имя адреса.", "Նշեք կայքի անունը և հասցեի անունը։"),
        ["create.badName"] = new("The site name must be 1 to {0} characters.", "Название сайта должно быть от 1 до {0} символов.", "Կայքի անունը պետք է լինի 1-ից {0} նիշ։"),
        ["create.badSlug"] = new("The address name must be 3 to 30 lowercase letters, digits or dashes, not starting or ending with a dash.", "Имя адреса: от 3 до 30 строчных букв, цифр или дефисов, без дефиса в начале и в конце.", "Հասցեի անունը՝ 3-ից 30 փոքրատառ, թվանշան կամ գծիկ, առանց գծիկի սկզբում և վերջում։"),
        ["create.exists"] = new("This hosting already has its site.", "У этого хостинга уже есть сайт.", "Այս հոսթինգն արդեն ունի իր կայքը։"),
        ["create.noDomain"] = new("Your hosting has no domain yet, so the site cannot be created.", "У вашего хостинга пока нет домена, поэтому сайт нельзя создать.", "Ձեր հոսթինգը դեռ տիրույթ չունի, ուստի կայքը չի կարող ստեղծվել։"),
        ["create.noHosting"] = new("Your hosting cannot take the AI site: it does not offer SSH access, websites and databases together. Please contact support.", "Ваш хостинг не может принять ИИ-сайт: на нём нет одновременно SSH-доступа, сайтов и баз данных. Обратитесь в поддержку.", "Ձեր հոսթինգը չի կարող ընդունել ԱԲ կայքը. դրա վրա միաժամանակ չկան SSH մուտք, կայքեր և տվյալների բազաներ։ Դիմեք աջակցության։"),
        ["create.noPhp"] = new("Your hosting offers no PHP {0} or newer, which the site needs.", "Ваш хостинг не предлагает PHP {0} или новее, а он нужен сайту.", "Ձեր հոսթինգը չի առաջարկում PHP {0} կամ ավելի նոր տարբերակ, որն անհրաժեշտ է կայքին։"),
        ["create.hostNotAllowed"] = new("This hosting service is not set up for AI sites, so the site cannot be created on it. Please contact support.", "Этот хостинг не подключён к ИИ-сайтам, поэтому сайт на нём создать нельзя. Обратитесь в поддержку.", "Այս հոսթինգը միացված չէ ԱԲ կայքերին, ուստի դրա վրա կայք ստեղծել հնարավոր չէ։ Դիմեք աջակցության։"),
        ["create.hostNotFound"] = new("The hosting service was not found.", "Хостинг не найден.", "Հոսթինգը չի գտնվել։"),
        ["create.hostUnavailable"] = new("The hosting service cannot take the site right now: it is not active or it lacks something the site needs.", "Хостинг сейчас не может принять сайт: он не активен или на нём нет нужных возможностей.", "Հոսթինգը հիմա չի կարող ընդունել կայքը. այն ակտիվ չէ կամ չունի անհրաժեշտ հնարավորությունները։"),
        ["create.hostLimitReached"] = new("The hosting service already has as many SSH keys or databases as allowed. Remove one in the hosting panel and try again.", "У хостинга уже максимальное число SSH-ключей или баз данных. Удалите одну в панели хостинга и попробуйте снова.", "Հոսթինգն արդեն ունի թույլատրված առավելագույն թվով SSH բանալիներ կամ տվյալների բազաներ։ Հեռացրեք մեկը հոսթինգի վահանակում և կրկին փորձեք։"),
        ["create.hostServerUnavailable"] = new("The hosting server did not answer. Please try again in a few minutes.", "Сервер хостинга не ответил. Попробуйте снова через несколько минут.", "Հոսթինգի սերվերը չպատասխանեց։ Կրկին փորձեք մի քանի րոպեից։"),
        ["create.hostInvalid"] = new("The hosting service could not set up the site's address. Please contact support.", "Хостинг не смог настроить адрес сайта. Обратитесь в поддержку.", "Հոսթինգը չկարողացավ կարգավորել կայքի հասցեն։ Դիմեք աջակցության։"),
        ["create.hostConflict"] = new("The site's address, or its preview address, already belongs to another website of your hosting account. Remove that website and try again.", "Адрес сайта или его предпросмотра уже принадлежит другому сайту вашего хостинга. Удалите тот сайт и попробуйте снова.", "Կայքի հասցեն կամ նրա նախադիտման հասցեն արդեն պատկանում է ձեր հոսթինգի մեկ այլ կայքի։ Հեռացրեք այդ կայքը և կրկին փորձեք։"),
        ["create.slugTaken"] = new("That address name is taken; choose another.", "Это имя адреса занято, выберите другое.", "Այդ հասցեի անունը զբաղված է, ընտրեք այլ անուն։"),
        ["create.targetShared"] = new("That hosting account is already used by another site.", "Этот хостинг уже используется другим сайтом.", "Այդ հոսթինգն արդեն օգտագործվում է այլ կայքի կողմից։"),
        ["create.done"] = new("Your site is created. Describe it to the AI on the Chat tab.", "Сайт создан. Опишите его ИИ на вкладке «Чат».", "Կայքը ստեղծված է։ Նկարագրեք այն ԱԲ-ին «Զրույց» ներդիրում։"),
        ["site.state.active"] = new("Active", "Активен", "Ակտիվ"),
        ["site.elsewhere"] = new("This service has no AI site. Open the AI site tab of the service your site is built on.", "У этой услуги нет AI-сайта. Откройте вкладку AI-сайта той услуги, на которой строится ваш сайт.", "Այս ծառայությունը ԱԲ կայք չունի։ Բացեք այն ծառայության ԱԲ կայքի ներդիրը, որի վրա կառուցվում է ձեր կայքը։"),
        ["site.state.none"] = new("Not created yet", "Ещё не создан", "Դեռ ստեղծված չէ"),
        ["site.state.settingUp"] = new("Being set up", "Настраивается", "Կարգավորվում է"),
        ["versions.live"] = new("Live", "Опубликована", "Հրապարակված"),
        ["versions.removed"] = new("The version was removed.", "Версия удалена.", "Տարբերակը ջնջված է։"),
        ["versions.removeNumber"] = new("Name the number of the version to remove.", "Укажите номер версии для удаления.", "Նշեք ջնջվող տարբերակի համարը։"),
        ["versions.removeNotFound"] = new("There is no such version.", "Такой версии нет.", "Այդպիսի տարբերակ չկա։"),
        ["versions.removeInUse"] = new("This version is still in use: live, on the preview, kept for undo, the newest or under edit.", "Эта версия ещё используется: опубликована, на предпросмотре, нужна для отката, самая новая или в правке.", "Այս տարբերակը դեռ օգտագործվում է․ հրապարակված է, preview-ում է, պահված է հետ վերադարձի համար, ամենավերջինն է կամ խմբագրվում է։"),
        ["versions.onPreview"] = new("On preview", "В предпросмотре", "Նախադիտման մեջ"),
        ["versions.state.draft"] = new("Draft", "Черновик", "Սևագիր"),
        ["versions.state.checking"] = new("Checking", "Проверяется", "Ստուգվում է"),
        ["versions.state.checked"] = new("Checked", "Проверена", "Ստուգված է"),
        ["versions.state.failed"] = new("Failed", "Ошибка", "Ձախողված"),
        ["versions.state.building"] = new("Building", "Собирается", "Կառուցվում է"),
        ["versions.state.built"] = new("Built", "Собрана", "Կառուցված է"),
        ["publish.started"] = new("Version {0} is being published to your live site.", "Версия {0} публикуется на рабочий сайт.", "{0} տարբերակը հրապարակվում է ձեր գործող կայքում։"),
        ["publish.stale"] = new("The version on this button is no longer the one on your preview, so nothing was published. Check the new version and publish again.", "Версия на этой кнопке уже не та, что в предпросмотре, поэтому ничего не опубликовано. Проверьте новую версию и опубликуйте снова.", "Այս կոճակի տարբերակն այլևս նախադիտման տարբերակը չէ, ուստի ոչինչ չի հրապարակվել։ Ստուգեք նոր տարբերակը և կրկին հրապարակեք։"),
        ["publish.nothingOnPreview"] = new("Nothing is on the preview yet; ask the AI for a change first.", "В предпросмотре пока ничего нет; сначала попросите ИИ что-нибудь изменить.", "Նախադիտման մեջ դեռ ոչինչ չկա. նախ խնդրեք ԱԲ-ին ինչ-որ բան փոխել։"),
        ["publish.inProgress"] = new("A publish is already running; wait for it to finish.", "Публикация уже идёт; дождитесь её окончания.", "Հրապարակումն արդեն ընթանում է. սպասեք դրա ավարտին։"),
        ["publish.needsApproval"] = new("This version changes the database in a way that needs approval before it can be published.", "Эта версия меняет базу данных так, что перед публикацией нужно одобрение.", "Այս տարբերակը փոխում է տվյալների բազան այնպես, որ հրապարակելուց առաջ պահանջվում է հաստատում։"),
        ["publish.notReady"] = new("This version is not ready to be published yet.", "Эта версия ещё не готова к публикации.", "Այս տարբերակը դեռ պատրաստ չէ հրապարակման։"),
        ["chat.badMessage"] = new("Write a message of up to {0} characters.", "Напишите сообщение длиной до {0} символов.", "Գրեք մինչև {0} նիշ հաղորդագրություն։"),
        ["chat.noSite"] = new("Create your site first.", "Сначала создайте сайт.", "Նախ ստեղծեք կայքը։"),
        ["chat.orderCredits"] = new("The AI needs AI credits. Order them: {0}", "Для работы ИИ нужны кредиты ИИ. Закажите их: {0}", "ԱԲ-ի համար անհրաժեշտ են ԱԲ կրեդիտներ։ Պատվիրեք դրանք՝ {0}"),
        ["chat.noCredits"] = new("Not enough AI credits for this request.", "Недостаточно кредитов ИИ для этого запроса.", "Այս հարցման համար ԱԲ կրեդիտները բավարար չեն։"),
        ["aiKey.missing"] = new("The AI key is missing, so the AI cannot work. The administrator must add one in the plugin settings.", "ИИ-ключ не задан, поэтому ИИ не может работать. Администратор должен добавить его в настройках плагина.", "ԱԲ բանալին բացակայում է, ուստի ԱԲ-ն չի կարող աշխատել։ Ադմինիստրատորը պետք է այն ավելացնի պլագինի կարգավորումներում։"),
        ["aiKey.invalid"] = new("The AI key is not valid, so the AI cannot work. The administrator must check it in the plugin settings.", "ИИ-ключ недействителен, поэтому ИИ не может работать. Администратор должен проверить его в настройках плагина.", "ԱԲ բանալին վավեր չէ, ուստի ԱԲ-ն չի կարող աշխատել։ Ադմինիստրատորը պետք է ստուգի այն պլագինի կարգավորումներում։"),
        ["aiKey.revoked"] = new("The AI key was revoked, so the AI cannot work. The administrator must replace it in the plugin settings.", "ИИ-ключ отозван, поэтому ИИ не может работать. Администратор должен заменить его в настройках плагина.", "ԱԲ բանալին չեղարկվել է, ուստի ԱԲ-ն չի կարող աշխատել։ Ադմինիստրատորը պետք է այն փոխարինի պլագինի կարգավորումներում։"),
        ["aiKey.expired"] = new("The AI key has expired, so the AI cannot work. The administrator must replace it in the plugin settings.", "Срок действия ИИ-ключа истёк, поэтому ИИ не может работать. Администратор должен заменить его в настройках плагина.", "ԱԲ բանալու գործողության ժամկետը լրացել է, ուստի ԱԲ-ն չի կարող աշխատել։ Ադմինիստրատորը պետք է այն փոխարինի պլագինի կարգավորումներում։"),
        ["chat.paused"] = new("The AI is paused because the AI credits renewal is unpaid.", "ИИ приостановлен: продление кредитов ИИ не оплачено.", "ԱԲ-ն դադարեցված է, քանի որ ԱԲ կրեդիտների երկարաձգումը վճարված չէ։"),
        ["chat.rateLimited"] = new("The AI has reached its usage limit for the moment. Please try again in a few minutes.", "ИИ временно достиг лимита запросов. Попробуйте через несколько минут.", "ԱԲ-ն ժամանակավորապես հասել է հարցումների սահմանաչափին։ Խնդրում ենք փորձել մի քանի րոպեից։"),
        ["chat.oneAtATime"] = new("The AI is still working on your previous message; wait for it to finish.", "ИИ ещё работает над предыдущим сообщением; дождитесь окончания.", "ԱԲ-ն դեռ աշխատում է նախորդ հաղորդագրության վրա. սպասեք դրա ավարտին։"),
        ["chat.unavailable"] = new("The AI service is temporarily unavailable. Please try again shortly.", "Сервис ИИ временно недоступен. Попробуйте чуть позже.", "ԱԲ ծառայությունը ժամանակավորապես հասանելի չէ։ Խնդրում ենք փորձել քիչ անց։"),
        ["chat.timeout"] = new("The AI took too long to answer. Please try again.", "ИИ отвечал слишком долго. Попробуйте ещё раз.", "ԱԲ-ն չափազանց երկար էր պատասխանում։ Խնդրում ենք կրկին փորձել։"),
        ["chat.adminIssue"] = new("The AI is temporarily unavailable. We have been notified and are fixing it.", "ИИ временно недоступен. Мы уже уведомлены и исправляем это.", "ԱԲ-ն ժամանակավորապես հասանելի չէ։ Մենք արդեն տեղեկացված ենք և շտկում ենք խնդիրը։"),
        ["chat.failed"] = new("The AI could not finish this request. Please try again.", "ИИ не смог выполнить запрос. Попробуйте ещё раз.", "ԱԲ-ն չկարողացավ ավարտել հարցումը։ Խնդրում ենք կրկին փորձել։"),
        ["chat.newConversationNext"] = new("The AI got stuck; your next message starts a new conversation.", "ИИ зашёл в тупик; следующее сообщение начнёт новый разговор.", "ԱԲ-ն խճճվեց. ձեր հաջորդ հաղորդագրությունը կսկսի նոր զրույց։"),
        ["chat.creditsLeft"] = new("AI credits left: {0}", "Осталось кредитов ИИ: {0}", "Մնացած ԱԲ կրեդիտներ՝ {0}"),
        ["chat.stillWorking"] = new("Still working on your last message. The answer shows here when it is ready.", "ИИ ещё работает над вашим последним сообщением. Ответ появится здесь, когда будет готов.", "ԱԲ-ն դեռ աշխատում է ձեր վերջին հաղորդագրության վրա։ Պատասխանը կհայտնվի այստեղ, երբ պատրաստ լինի։"),
        ["chat.reset"] = new("A new conversation starts with your next message.", "Новый разговор начнётся со следующего сообщения.", "Նոր զրույցը կսկսվի ձեր հաջորդ հաղորդագրությամբ։"),
        ["tool.reading"] = new("Reading your site…", "Читаю сайт…", "Կարդում եմ կայքը…"),
        ["tool.writing"] = new("Editing your site…", "Редактирую сайт…", "Խմբագրում եմ կայքը…"),
        ["tool.saving"] = new("Saving a new version…", "Сохраняю новую версию…", "Պահպանում եմ նոր տարբերակը…"),
        ["tool.checking"] = new("Checking the new version…", "Проверяю новую версию…", "Ստուգում եմ նոր տարբերակը…"),
        ["tool.deploying"] = new("Putting it on your preview…", "Выкладываю в предпросмотр…", "Տեղադրում եմ նախադիտման մեջ…"),
        ["tool.working"] = new("Working on your site…", "Работаю над сайтом…", "Աշխատում եմ կայքի վրա…"),
        ["tool.failed"] = new("A step did not work; the AI tries another way.", "Шаг не удался; ИИ попробует иначе.", "Քայլը չստացվեց. ԱԲ-ն կփորձի այլ կերպ։"),
        ["state.none"] = new("No site yet", "Сайта ещё нет", "Կայք դեռ չկա"),
        ["state.live"] = new("Live: version {0}", "Опубликована версия {0}", "Հրապարակված է {0} տարբերակը"),
        ["state.noLive"] = new("Not published yet", "Ещё не опубликован", "Դեռ հրապարակված չէ"),
        ["state.ready"] = new("Ready to publish: version {0}", "Готова к публикации версия {0}", "Հրապարակման պատրաստ է {0} տարբերակը"),
        ["state.credits"] = new("{0} AI credits", "Кредитов ИИ: {0}", "ԱԲ կրեդիտներ՝ {0}"),
        ["state.publish"] = new("Publish version {0}", "Опубликовать версию {0}", "Հրապարակել {0} տարբերակը"),
        ["note.live"] = new("Live, version {0}", "Опубликовано, версия {0}", "Հրապարակված է, {0} տարբերակ"),
        ["result.charged"] = new("{0} credits charged.", "Списано кредитов: {0}.", "Գանձվել է {0} կրեդիտ։"),
        ["result.retry"] = new("Try again", "Попробовать снова", "Կրկին փորձել"),
        ["checks.summary"] = new("Checks passed: {0} of {1}", "Проверок пройдено: {0} из {1}", "Անցած ստուգումներ՝ {0}-ը {1}-ից"),
        ["undo.nothing"] = new("There is no earlier version to go back to.", "Нет более ранней версии, к которой можно вернуться.", "Վերադառնալու ավելի վաղ տարբերակ չկա։"),
        ["undo.stale"] = new("Your preview has moved on from this change, so nothing was undone. Check what it shows now.", "Предпросмотр уже ушёл дальше этого изменения, поэтому ничего не отменено. Проверьте, что он показывает сейчас.", "Նախադիտումն արդեն առաջ է գնացել այս փոփոխությունից, ուստի ոչինչ չի չեղարկվել։ Ստուգեք, թե հիմա ինչ է այն ցույց տալիս։"),
        ["undo.started"] = new("Your preview is going back to the previous version.", "Предпросмотр возвращается к предыдущей версии.", "Նախադիտումը վերադառնում է նախորդ տարբերակին։"),
        ["result.reason.siteData"] = new("The page data was not valid.", "Данные страницы оказались неверными.", "Էջի տվյալները վավեր չէին։"),
        ["result.reason.code"] = new("The site's code has an error.", "В коде сайта есть ошибка.", "Կայքի կոդում սխալ կա։"),
        ["result.reason.tests"] = new("The site's automatic tests did not pass.", "Автоматические тесты сайта не пройдены.", "Կայքի ավտոմատ թեստերը չանցան։"),
        ["result.reason.policy"] = new("The change touched something the AI may not change.", "Изменение затронуло то, что ИИ менять нельзя.", "Փոփոխությունը դիպավ մի բանի, որը ԱԲ-ն չի կարող փոխել։"),
        ["result.reason.other"] = new("The version did not pass its checks.", "Версия не прошла проверки.", "Տարբերակը չանցավ ստուգումները։"),
        ["result.unchanged"] = new("Your preview and live site did not change.", "Предпросмотр и рабочий сайт не изменились.", "Նախադիտումը և գործող կայքը չեն փոխվել։"),
        ["result.failedTitle"] = new("Version {0} was not applied", "Версия {0} не применена", "{0} տարբերակը չկիրառվեց"),
        ["result.pendingTitle"] = new("Version {0} is not on the preview", "Версии {0} нет в предпросмотре", "{0} տարբերակը նախադիտման մեջ չէ"),
        ["result.pendingText"] = new("It was saved but did not reach your preview. Your live site did not change.", "Она сохранена, но не попала в предпросмотр. Рабочий сайт не изменился.", "Այն պահպանվել է, բայց չի հասել նախադիտմանը։ Գործող կայքը չի փոխվել։"),
        ["result.noLive"] = new("Nothing is published yet.", "Пока ничего не опубликовано.", "Դեռ ոչինչ հրապարակված չէ։"),
        ["result.stillLive"] = new("Your live site still shows version {0}.", "На рабочем сайте пока версия {0}.", "Գործող կայքը դեռ ցույց է տալիս {0} տարբերակը։"),
        ["result.readyTitle"] = new("Version {0} is ready to review", "Версия {0} готова к просмотру", "{0} տարբերակը պատրաստ է դիտման"),
        ["result.unknownTitle"] = new("Could not read the result", "Не удалось узнать результат", "Չհաջողվեց իմանալ արդյունքը"),
        ["result.unknownText"] = new("See the Versions tab for what happened to this change.", "Что стало с этим изменением, смотрите на вкладке «Версии».", "Այս փոփոխության արդյունքը տեսեք «Տարբերակներ» ներդիրում։"),
        ["result.publishConfirm"] = new("Publish the version on your preview to your live site?", "Опубликовать версию из предпросмотра на рабочий сайт?", "Հրապարակե՞լ նախադիտման տարբերակը գործող կայքում։"),
        ["result.undo"] = new("Undo this change", "Отменить это изменение", "Չեղարկել այս փոփոխությունը"),
        ["result.undoConfirm"] = new("Put the previous version back on your preview?", "Вернуть предыдущую версию в предпросмотр?", "Վերադարձնե՞լ նախորդ տարբերակը նախադիտմանը։"),
        ["tool.checksFailed"] = new("The checks did not pass", "Проверки не пройдены", "Ստուգումները չանցան"),
        ["tool.deployFailed"] = new("Could not put it on your preview", "Не удалось выложить в предпросмотр", "Չհաջողվեց տեղադրել նախադիտման մեջ"),
        ["tool.readingDone"] = new("Read your site", "Сайт прочитан", "Կայքը կարդացված է"),
        ["tool.writingDone"] = new("Edited your site", "Сайт отредактирован", "Կայքը խմբագրված է"),
        ["tool.savingDone"] = new("Saved a new version", "Новая версия сохранена", "Նոր տարբերակը պահպանված է"),
        ["tool.checkingDone"] = new("Ran the checks", "Проверки выполнены", "Ստուգումները կատարված են"),
        ["tool.deployingDone"] = new("Put it on your preview", "Выложено в предпросмотр", "Տեղադրված է նախադիտման մեջ"),
        ["tool.workingDone"] = new("Worked on your site", "Работа над сайтом выполнена", "Կայքի վրա աշխատանքը կատարված է"),
        ["restore.number"] = new("Name the number of the version to restore.", "Укажите номер версии для восстановления.", "Նշեք վերականգնվող տարբերակի համարը։"),
        ["restore.started"] = new("Version {0} is being put on your preview. Check it there, then publish it; your live site did not change.", "Версия {0} выкладывается в предпросмотр. Проверьте её там и опубликуйте; рабочий сайт не изменился.", "{0} տարբերակը տեղադրվում է նախադիտման մեջ։ Ստուգեք այն այնտեղ և հրապարակեք. գործող կայքը չի փոխվել։"),
        ["restore.notReady"] = new("This version cannot be put on the preview: it has to be built and passed its checks first.", "Эту версию нельзя выложить в предпросмотр: сначала она должна быть собрана и пройти проверки.", "Այս տարբերակը հնարավոր չէ տեղադրել նախադիտման մեջ. այն նախ պետք է կառուցված լինի և անցած լինի ստուգումները։"),
        ["admin.rollbackNothing"] = new("There is no earlier live version to go back to.", "Нет более ранней опубликованной версии, к которой можно вернуться.", "Վերադառնալու ավելի վաղ հրապարակված տարբերակ չկա։"),
        ["admin.rollbackStale"] = new("The live site has moved on from the version on this page, so nothing was rolled back. Reload the page and check it.", "Рабочий сайт уже ушёл дальше версии на этой странице, поэтому откат не выполнен. Обновите страницу и проверьте.", "Գործող կայքն արդեն անցել է այս էջի տարբերակից, ուստի հետադարձ չի կատարվել։ Թարմացրեք էջը և ստուգեք։"),
        ["admin.rollbackStarted"] = new("The live site is going back to the version that was live before.", "Рабочий сайт возвращается к версии, которая была опубликована раньше.", "Գործող կայքը վերադառնում է նախկինում հրապարակված տարբերակին։"),
        ["admin.statusConnected"] = new("Connected", "Подключено", "Միացված է"),
        ["admin.statusNotConnected"] = new("Not connected", "Не подключено", "Միացված չէ"),
        ["admin.purposeCredits"] = new("AI credits pack", "Пакет кредитов ИИ", "ԱԲ կրեդիտների փաթեթ"),
        ["admin.startCreditsValue"] = new("{0} credits", "{0} кредитов", "{0} կրեդիտ"),
        ["admin.startCreditsNone"] = new("None", "Нет", "Չկա"),
        ["admin.versionUnknown"] = new("unknown", "неизвестна", "անհայտ"),
        ["refund.creditsUsed"] = new("AI credits already used: {0:0.##} of {1:0.##}.", "Кредиты ИИ уже использованы: {0:0.##} из {1:0.##}.", "ԱԲ կրեդիտներն արդեն օգտագործվել են՝ {0:0.##} {1:0.##}-ից։"),
    };

    /// <summary>Gets the keys of every sentence.</summary>
    public static IReadOnlyCollection<string> Keys => All.Keys;

    /// <summary>A sentence in a language.</summary>
    /// <param name="key">The sentence.</param>
    /// <param name="language">The call's two-letter language.</param>
    /// <param name="args">Values for its placeholders.</param>
    /// <returns>The sentence.</returns>
    public static string Get(string key, string? language, params object[] args)
    {
        var text = All[key].In(language);
        return args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
    }
}
