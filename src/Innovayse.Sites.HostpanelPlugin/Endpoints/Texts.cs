using System.Globalization;

namespace Innovayse.Sites.HostpanelPlugin.Endpoints;

/// <summary>
/// The sentences the plugin answers with, in the three languages the host speaks (English when the call names another).
/// A sentence never carries a key, an address, an owner reference or an upstream detail.
/// </summary>
internal static class Texts
{
    /// <summary>The language of a sentence nobody asked a language for, such as the host's status line.</summary>
    public const string DefaultLanguage = "en";

    /// <summary>Every sentence: English, Russian, Armenian.</summary>
    private static readonly Dictionary<string, (string En, string Ru, string Hy)> All = new(StringComparer.Ordinal)
    {
        ["status.connected"] = ("Connected to innovayse-sites and innovayse-ai.", "Подключено к innovayse-sites и innovayse-ai.", "Միացված է innovayse-sites-ին և innovayse-ai-ին։"),
        ["status.settings"] = ("Setting \"{0}\" is missing or invalid.", "Настройка «{0}» не задана или неверна.", "«{0}» կարգավորումը բացակայում է կամ սխալ է։"),
        ["status.refused"] = ("Key refused by {0}.", "{0} не принимает ключ.", "{0}-ն չի ընդունում բանալին։"),
        ["status.unreachable"] = ("{0} is not reachable.", "{0} недоступен.", "{0}-ն հասանելի չէ։"),
        ["status.failed"] = ("{0} answered with an error.", "{0} ответил ошибкой.", "{0}-ն պատասխանեց սխալով։"),
        ["plugin.notConfigured"] = ("The site builder is not configured yet.", "Конструктор сайтов ещё не настроен.", "Կայքերի կառուցիչը դեռ կարգավորված չէ։"),
        ["site.notFound"] = ("No such site.", "Такого сайта нет.", "Այդպիսի կայք չկա։"),
        ["site.suspended"] = ("Your hosting is suspended; the AI site builder is available again once it is active.", "Ваш хостинг приостановлен; конструктор сайтов снова будет доступен, когда он станет активным.", "Ձեր հոսթինգը կասեցված է. ԱԲ կայքերի կառուցիչը կրկին հասանելի կլինի, երբ այն ակտիվ լինի։"),
        ["site.unavailable"] = ("The site builder is not available right now. Please try again shortly.", "Конструктор сайтов сейчас недоступен. Попробуйте чуть позже.", "Կայքերի կառուցիչը հիմա հասանելի չէ։ Խնդրում ենք փորձել քիչ անց։"),
        ["create.badBody"] = ("Send a site name and an address name.", "Укажите название сайта и имя адреса.", "Նշեք կայքի անունը և հասցեի անունը։"),
        ["create.badName"] = ("The site name must be 1 to {0} characters.", "Название сайта должно быть от 1 до {0} символов.", "Կայքի անունը պետք է լինի 1-ից {0} նիշ։"),
        ["create.badSlug"] = ("The address name must be 3 to 30 lowercase letters, digits or dashes, not starting or ending with a dash.", "Имя адреса: от 3 до 30 строчных букв, цифр или дефисов, без дефиса в начале и в конце.", "Հասցեի անունը՝ 3-ից 30 փոքրատառ, թվանշան կամ գծիկ, առանց գծիկի սկզբում և վերջում։"),
        ["create.exists"] = ("This hosting already has its site.", "У этого хостинга уже есть сайт.", "Այս հոսթինգն արդեն ունի իր կայքը։"),
        ["create.noStage"] = ("A site needs a free stage hosting account. Order one: {0}", "Для сайта нужен свободный тестовый хостинг. Закажите его: {0}", "Կայքի համար անհրաժեշտ է ազատ փորձնական հոսթինգ։ Պատվիրեք այն՝ {0}"),
        ["create.slugTaken"] = ("That address name is taken; choose another.", "Это имя адреса занято, выберите другое.", "Այդ հասցեի անունը զբաղված է, ընտրեք այլ անուն։"),
        ["create.targetShared"] = ("That hosting account is already used by another site.", "Этот хостинг уже используется другим сайтом.", "Այդ հոսթինգն արդեն օգտագործվում է այլ կայքի կողմից։"),
        ["create.noSsh"] = ("SSH access to your hosting is not available, so the site cannot be deployed to it.", "SSH-доступ к хостингу недоступен, поэтому сайт нельзя на него развернуть.", "Ձեր հոսթինգի SSH մուտքը հասանելի չէ, ուստի կայքը չի կարող տեղադրվել դրա վրա։"),
        ["site.state.active"] = ("Active", "Активен", "Ակտիվ"),
        ["site.state.none"] = ("Not created yet", "Ещё не создан", "Դեռ ստեղծված չէ"),
        ["versions.live"] = ("Live", "Опубликована", "Հրապարակված"),
        ["versions.onStage"] = ("On stage", "На тестовом сайте", "Փորձնական կայքում"),
        ["publish.started"] = ("Version {0} is being published to your live site.", "Версия {0} публикуется на рабочий сайт.", "{0} տարբերակը հրապարակվում է ձեր գործող կայքում։"),
        ["publish.nothingOnStage"] = ("Nothing is live on stage yet; ask the AI for a change first.", "На тестовом сайте ещё ничего нет; сначала попросите ИИ что-нибудь изменить.", "Փորձնական կայքում դեռ ոչինչ չկա. նախ խնդրեք ԱԲ-ին ինչ-որ բան փոխել։"),
        ["publish.inProgress"] = ("A publish is already running; wait for it to finish.", "Публикация уже идёт; дождитесь её окончания.", "Հրապարակումն արդեն ընթանում է. սպասեք դրա ավարտին։"),
        ["publish.needsApproval"] = ("This version changes the database in a way that needs approval before it can be published.", "Эта версия меняет базу данных так, что перед публикацией нужно одобрение.", "Այս տարբերակը փոխում է տվյալների բազան այնպես, որ հրապարակելուց առաջ պահանջվում է հաստատում։"),
        ["publish.notReady"] = ("This version is not ready to be published yet.", "Эта версия ещё не готова к публикации.", "Այս տարբերակը դեռ պատրաստ չէ հրապարակման։"),
        ["chat.badMessage"] = ("Write a message of up to {0} characters.", "Напишите сообщение длиной до {0} символов.", "Գրեք մինչև {0} նիշ հաղորդագրություն։"),
        ["chat.noSite"] = ("Create your site first, on the Create tab.", "Сначала создайте сайт на вкладке «Создание».", "Նախ ստեղծեք կայքը «Ստեղծում» ներդիրում։"),
        ["chat.orderCredits"] = ("The AI needs AI credits. Order them: {0}", "Для работы ИИ нужны кредиты ИИ. Закажите их: {0}", "ԱԲ-ի համար անհրաժեշտ են ԱԲ կրեդիտներ։ Պատվիրեք դրանք՝ {0}"),
        ["chat.noCredits"] = ("Not enough AI credits for this request.", "Недостаточно кредитов ИИ для этого запроса.", "Այս հարցման համար ԱԲ կրեդիտները բավարար չեն։"),
        ["chat.paused"] = ("The AI is paused because the AI credits renewal is unpaid.", "ИИ приостановлен: продление кредитов ИИ не оплачено.", "ԱԲ-ն դադարեցված է, քանի որ ԱԲ կրեդիտների երկարաձգումը վճարված չէ։"),
        ["chat.rateLimited"] = ("The AI has reached its usage limit for the moment. Please try again in a few minutes.", "ИИ временно достиг лимита запросов. Попробуйте через несколько минут.", "ԱԲ-ն ժամանակավորապես հասել է հարցումների սահմանաչափին։ Խնդրում ենք փորձել մի քանի րոպեից։"),
        ["chat.oneAtATime"] = ("The AI is still working on your previous message; wait for it to finish.", "ИИ ещё работает над предыдущим сообщением; дождитесь окончания.", "ԱԲ-ն դեռ աշխատում է նախորդ հաղորդագրության վրա. սպասեք դրա ավարտին։"),
        ["chat.unavailable"] = ("The AI service is temporarily unavailable. Please try again shortly.", "Сервис ИИ временно недоступен. Попробуйте чуть позже.", "ԱԲ ծառայությունը ժամանակավորապես հասանելի չէ։ Խնդրում ենք փորձել քիչ անց։"),
        ["chat.timeout"] = ("The AI took too long to answer. Please try again.", "ИИ отвечал слишком долго. Попробуйте ещё раз.", "ԱԲ-ն չափազանց երկար էր պատասխանում։ Խնդրում ենք կրկին փորձել։"),
        ["chat.adminIssue"] = ("The AI is temporarily unavailable. We have been notified and are fixing it.", "ИИ временно недоступен. Мы уже уведомлены и исправляем это.", "ԱԲ-ն ժամանակավորապես հասանելի չէ։ Մենք արդեն տեղեկացված ենք և շտկում ենք խնդիրը։"),
        ["chat.failed"] = ("The AI could not finish this request. Please try again.", "ИИ не смог выполнить запрос. Попробуйте ещё раз.", "ԱԲ-ն չկարողացավ ավարտել հարցումը։ Խնդրում ենք կրկին փորձել։"),
        ["chat.newConversationNext"] = ("The AI got stuck; your next message starts a new conversation.", "ИИ зашёл в тупик; следующее сообщение начнёт новый разговор.", "ԱԲ-ն խճճվեց. ձեր հաջորդ հաղորդագրությունը կսկսի նոր զրույց։"),
        ["chat.creditsLeft"] = ("AI credits left: {0}", "Осталось кредитов ИИ: {0}", "Մնացած ԱԲ կրեդիտներ՝ {0}"),
        ["chat.reset"] = ("A new conversation starts with your next message.", "Новый разговор начнётся со следующего сообщения.", "Նոր զրույցը կսկսվի ձեր հաջորդ հաղորդագրությամբ։"),
        ["chat.openPreview"] = ("Open preview", "Открыть превью", "Բացել նախադիտումը"),
        ["tool.reading"] = ("Reading your site…", "Читаю сайт…", "Կարդում եմ կայքը…"),
        ["tool.writing"] = ("Editing your site…", "Редактирую сайт…", "Խմբագրում եմ կայքը…"),
        ["tool.saving"] = ("Saving a new version…", "Сохраняю новую версию…", "Պահպանում եմ նոր տարբերակը…"),
        ["tool.checking"] = ("Checking the new version…", "Проверяю новую версию…", "Ստուգում եմ նոր տարբերակը…"),
        ["tool.deploying"] = ("Putting it on your stage address…", "Выкладываю на тестовый адрес…", "Տեղադրում եմ փորձնական հասցեում…"),
        ["tool.working"] = ("Working on your site…", "Работаю над сайтом…", "Աշխատում եմ կայքի վրա…"),
        ["tool.failed"] = ("A step did not work; the AI tries another way.", "Шаг не удался; ИИ попробует иначе.", "Քայլը չստացվեց. ԱԲ-ն կփորձի այլ կերպ։"),
        ["admin.keysConfigured"] = ("Both keys are configured.", "Оба ключа заданы.", "Երկու բանալիներն էլ կարգավորված են։"),
    };

    /// <summary>A sentence in a language.</summary>
    /// <param name="key">The sentence.</param>
    /// <param name="language">The call's two-letter language.</param>
    /// <param name="args">Values for its placeholders.</param>
    /// <returns>The sentence.</returns>
    public static string Get(string key, string? language, params object[] args)
    {
        var (en, ru, hy) = All[key];
        var text = language switch
        {
            "ru" => ru,
            "hy" => hy,
            _ => en,
        };
        return args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
    }
}
