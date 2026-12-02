namespace Yad.Core;

/// <summary>UI text in English (default) and Arabic.</summary>
public static class L
{
    public static string Lang { get; set; } = "en";
    public static bool Rtl => Lang == "ar";

    private static readonly Dictionary<string, (string En, string Ar)> Map = new()
    {
        ["nav.home"] = ("Home", "الرئيسية"),
        ["nav.buttons"] = ("Buttons", "الأزرار"),
        ["nav.sticks"] = ("Sticks & triggers", "العصي والزناد"),
        ["nav.gyro"] = ("Gyro & touchpad", "الجيرو والتاتش"),
        ["nav.profiles"] = ("Profiles", "البروفايلات"),
        ["nav.settings"] = ("Settings", "الإعدادات"),
        ["nav.help"] = ("Help", "المساعدة"),
        ["startup"] = ("Start with Windows", "يشتغل مع الويندوز"),

        ["conn.none"] = ("No controller", "ما في يد متصلة"),
        ["conn.usb"] = ("USB", "سلك"),
        ["conn.bt"] = ("Bluetooth", "بلوتوث"),
        ["chip.wired"] = ("Wired", "سلك"),
        ["chip.bt"] = ("Bluetooth", "بلوتوث"),
        ["chip.player"] = ("Player 1", "اللاعب 1"),
        ["charging"] = ("charging", "يشحن"),

        ["hero.ready"] = ("Your controller is ready", "يدك جاهزة"),
        ["hero.connect"] = ("Connect your controller", "وصّل يدك"),
        ["hero.connectBody"] = ("Plug in your DualSense with a USB cable or pair it over Bluetooth. Yed finds it on its own.",
                               "وصّل الـ DualSense بالسلك أو بالبلوتوث، وYed يلقاها بروحه."),
        ["hero.body"] = ("Games currently see {0}. Yed switches automatically when a game needs something else.",
                         "الألعاب تشوف الحين {0}. Yed يحوّل بروحه لما تحتاج لعبة شي ثاني."),
        ["hero.bodyGame"] = ("{1} is running, so games see {0}.", "{1} شغالة، فالألعاب تشوف {0}."),
        ["see.ps"] = ("a PlayStation controller", "يد بلايستيشن"),
        ["see.xbox"] = ("an Xbox controller", "يد Xbox"),
        ["see.native"] = ("your DualSense directly", "الـ DualSense مباشرة"),
        ["btn.customize"] = ("Customize buttons", "خصّص الأزرار"),
        ["btn.rumble"] = ("Test rumble", "جرّب الاهتزاز"),

        ["modes.title"] = ("Games see this controller", "الألعاب تشوف هذي اليد"),
        ["mode.ps"] = ("PlayStation", "بلايستيشن"),
        ["mode.ps.hint"] = ("PlayStation button icons", "أيقونات أزرار بلايستيشن"),
        ["mode.xbox"] = ("Xbox", "Xbox"),
        ["mode.xbox.hint"] = ("For games that only support Xbox", "للألعاب اللي ما تدعم إلا Xbox"),
        ["mode.native"] = ("Native DualSense", "DualSense الأصلية"),
        ["mode.native.hint"] = ("No virtual controller", "بدون يد وهمية"),

        ["light.title"] = ("Light bar", "لون اللمبة"),

        ["live.title"] = ("Live input", "القراءة الحية"),
        ["live.left"] = ("Left stick", "العصا اليسار"),
        ["live.right"] = ("Right stick", "العصا اليمين"),
        ["live.triggers"] = ("Triggers", "الأزرار الخلفية"),
        ["live.last"] = ("Last button", "آخر زر"),
        ["live.none"] = ("Press any button", "اضغط أي زر"),

        ["warn.driver"] = ("The ViGEmBus driver isn't installed, so Yed can't create a virtual controller.",
                           "درايفر ViGEmBus مو مثبت، فـ Yed ما يقدر يسوي يد وهمية."),
        ["warn.ds4w"] = ("DS4Windows is running and creates its own Xbox controller. Close it, including from the tray.",
                         "DS4Windows شغال ويسوي يد Xbox ثانية. سكّره، حتى من جنب الساعة."),
        ["warn.steam"] = ("Seeing Xbox buttons in a Steam game? Open the game's Properties > Controller and choose Disable Steam Input.",
                          "تطلع أزرار Xbox في لعبة من ستيم؟ افتح Properties > Controller للعبة واختار Disable Steam Input."),

        ["soon"] = ("Coming soon", "قريباً"),
        ["soon.body"] = ("This page is on the way.", "هالصفحة جاية قريب."),

        ["profiles.title"] = ("Games with their own profile", "ألعاب لها بروفايل خاص"),
        ["profiles.body"] = ("While one of these games is running, Yed uses its profile, then goes back to the active profile when you close it.",
                             "لما تشتغل وحدة من هالألعاب، Yed يستخدم البروفايل حقها، ويرجع للبروفايل المفعّل لما تسكّرها."),
        ["profiles.listTitle"] = ("Profiles", "البروفايلات"),
        ["profiles.listBody"] = ("Each profile keeps what games see, the light color and the button map.",
                                 "كل بروفايل يحفظ شنو تشوف الألعاب، ولون اللمبة، وتوزيع الأزرار."),
        ["profiles.new"] = ("New profile", "بروفايل جديد"),
        ["profiles.newName"] = ("Profile {0}", "بروفايل {0}"),
        ["profiles.copyName"] = ("{0} copy", "نسخة من {0}"),
        ["profiles.namePlaceholder"] = ("Profile name", "اسم البروفايل"),
        ["profiles.renameTip"] = ("Click to rename", "اضغط عشان تغيّر الاسم"),
        ["profiles.default"] = ("Default", "الأساسي"),
        ["profiles.active"] = ("Active", "مفعّل"),
        ["profiles.setActive"] = ("Use", "استخدمه"),
        ["profiles.duplicate"] = ("Duplicate", "انسخ"),
        ["profiles.delete"] = ("Delete", "احذف"),
        ["profiles.cantDelete"] = ("The default profile can't be deleted", "ما تقدر تحذف البروفايل الأساسي"),
        ["profile.chipTip"] = ("Profile in use", "البروفايل المستخدم"),

        ["map.title"] = ("Button map", "توزيع الأزرار"),
        ["map.editing"] = ("Changes save to this profile", "التغييرات تنحفظ في هالبروفايل"),
        ["map.hint"] = ("Press a button on your controller to find its row.", "اضغط أي زر في اليد عشان تلقى سطره."),
        ["map.reset"] = ("Reset to default", "رجّع الأصلي"),
        ["map.same"] = ("Same button", "نفس الزر"),
        ["map.off"] = ("Disabled", "معطّل"),
        ["map.groupPad"] = ("CONTROLLER", "اليد"),
        ["map.groupMouse"] = ("MOUSE", "الماوس"),
        ["map.groupKeys"] = ("KEYBOARD", "الكيبورد"),
        ["mouse.Left"] = ("Left click", "كلك يسار"),
        ["mouse.Right"] = ("Right click", "كلك يمين"),
        ["mouse.Middle"] = ("Middle click", "كلك الوسط"),
        ["mouse.Back"] = ("Mouse back", "زر الماوس للخلف"),
        ["mouse.Forward"] = ("Mouse forward", "زر الماوس للأمام"),
        ["btn.touchpadClick"] = ("Touchpad click", "ضغطة التاتش باد"),
        ["profiles.empty"] = ("No games yet. Open a game, come back here and add it.", "ما في ألعاب. افتح اللعبة وارجع هني وضيفها."),
        ["profiles.add"] = ("Add running game", "أضف اللعبة المفتوحة"),
        ["profiles.addName"] = ("Add {0}", "أضف {0}"),
        ["profiles.listed"] = ("{0} is already listed", "{0} موجودة في القائمة"),
        ["profiles.remove"] = ("Remove", "شيل"),

        ["settings.language"] = ("Language", "اللغة"),
        ["settings.languageHint"] = ("Arabic switches the layout to right-to-left.", "العربي يقلب الواجهة من اليمين لليسار."),
        ["settings.startupHint"] = ("Yed starts in the tray when you sign in.", "Yed يشتغل جنب الساعة أول ما تفتح الجهاز."),
        ["settings.about"] = ("About", "عن البرنامج"),
        ["settings.aboutBody"] = ("Yed lets your DualSense work in PC games.", "Yed يخلي يد DualSense تشتغل في ألعاب الكمبيوتر."),

        ["help.1t"] = ("Game shows Xbox buttons", "اللعبة تطلع أزرار Xbox"),
        ["help.1"] = ("Some games only have Xbox icons. For Steam games, turn off Steam Input in the game's Controller settings.",
                      "بعض الألعاب ما فيها إلا أيقونات Xbox. ولو اللعبة من ستيم، طفّ Steam Input من إعدادات Controller للعبة."),
        ["help.2t"] = ("A game doesn't react to the controller", "اللعبة ما تتجاوب مع اليد"),
        ["help.2"] = ("Older games such as GTA IV only read Xbox controllers. Add the game in Profiles with the Xbox mode.",
                      "الألعاب القديمة مثل GTA IV ما تقرأ إلا يد Xbox. ضيف اللعبة في البروفايلات على وضع Xbox."),
        ["help.3t"] = ("Buttons press twice", "الأزرار تنضغط مرتين"),
        ["help.3"] = ("Close DS4Windows and other controller apps so only Yed reads the DualSense.",
                      "سكّر DS4Windows وأي برنامج يد ثاني، عشان Yed بس يقرأ الـ DualSense."),

        ["tray.open"] = ("Open Yed", "افتح Yed"),
        ["tray.exit"] = ("Exit", "اطلع"),

        ["btn.cross"] = ("Cross", "إكس"),
        ["btn.circle"] = ("Circle", "دائرة"),
        ["btn.square"] = ("Square", "مربع"),
        ["btn.triangle"] = ("Triangle", "مثلث"),
        ["btn.ps"] = ("PS", "PS"),
        ["btn.touchpad"] = ("Touchpad", "التاتش باد"),
        ["btn.create"] = ("Create", "Create"),
        ["btn.options"] = ("Options", "Options"),
        ["btn.mute"] = ("Mute", "كتم المايك"),
        ["btn.up"] = ("D-pad up", "الأسهم فوق"),
        ["btn.down"] = ("D-pad down", "الأسهم تحت"),
        ["btn.left"] = ("D-pad left", "الأسهم يسار"),
        ["btn.right"] = ("D-pad right", "الأسهم يمين"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var v) ? (Rtl ? v.Ar : v.En) : key;

    public static string F(string key, params object[] args) => string.Format(T(key), args);
}
