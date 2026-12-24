using System;
using System.Collections.Generic;
using System.Globalization;

namespace IcueAuraBridge.Setup
{
    // German is the source, English is kept in step. Wording follows the shared Hendrik4K vocabulary.
    static class L
    {
        public static string Lang = "de";

        public static void Init(string saved)
        {
            Lang = saved == "de" || saved == "en" ? saved
                : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en";
        }

        public static void Set(string lang) { if (lang == "de" || lang == "en") Lang = lang; }

        public static string T(string key)
        {
            string[] v;
            if (!D.TryGetValue(key, out v)) return key;
            return Lang == "de" ? v[0] : v[1];
        }

        public static string F(string key, params object[] args) { return string.Format(T(key), args); }

        static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]>
        {
            // shared vocabulary
            { "quick", new[] { "Schnell einrichten (empfohlen)", "Quick setup (recommended)" } },
            { "customize", new[] { "Anpassen", "Customize" } },
            { "what_happens", new[] { "Das passiert jetzt:", "Here's what will happen:" } },
            { "fix", new[] { "Beheben", "Fix" } },
            { "running", new[] { "Läuft.", "Up and running." } },
            { "open_icue", new[] { "iCUE öffnen", "Open iCUE" } },
            { "report", new[] { "Problem melden", "Report a problem" } },
            { "change", new[] { "Ändern", "Change" } },
            { "repair", new[] { "Reparieren", "Repair" } },
            { "remove", new[] { "Entfernen", "Remove" } },
            { "delete_settings", new[] { "Einstellungen auch löschen?", "Delete settings too?" } },

            // general
            { "tagline", new[] { "ASUS-Beleuchtung in iCUE, ohne Armoury Crate.", "ASUS lighting in iCUE, without Armoury Crate." } },
            { "close", new[] { "Schließen", "Close" } },
            { "back_btn", new[] { "< Zurück", "< Back" } },
            { "next", new[] { "Weiter >", "Next >" } },
            { "cancel", new[] { "Abbrechen", "Cancel" } },
            { "install", new[] { "Installieren", "Install" } },
            { "finish", new[] { "Fertig", "Done" } },
            { "later", new[] { "Später", "Later" } },
            { "off", new[] { "Aus", "Off" } },
            { "and", new[] { " und ", " and " } },
            { "busy", new[] { "Einen Moment …", "One moment …" } },
            { "err", new[] { "Etwas ist schiefgegangen:\n{0}\n\nDetails stehen in setup.log.", "Something went wrong:\n{0}\n\nDetails are in setup.log." } },
            { "admin_note", new[] { "Windows fragt gleich nach Adminrechten, weil iCUE die Bridge als Systemdienst lädt.",
                                    "Windows asks for admin rights next, because iCUE loads the bridge as a system service." } },
            { "admin_denied", new[] { "Ohne Administratorrechte geht es leider nicht. Es wurde nichts geändert.",
                                      "This doesn't work without administrator rights. Nothing was changed." } },

            // 1. check
            { "welcome_title", new[] { "Willkommen beim Setup von IcueAuraBridge", "Welcome to the IcueAuraBridge setup" } },
            { "welcome_text", new[] { "Damit erscheinen dein ASUS-Mainboard und deine ASUS-Grafikkarte in iCUE, ohne Armoury Crate.",
                                      "It brings your ASUS mainboard and graphics card into iCUE, without Armoury Crate." } },
            { "welcome_text2", new[] { "Zuerst prüft das Setup, ob alles passt. Geändert wird erst, wenn du auf „Installieren“ klickst.",
                                       "First the setup checks that everything fits. Nothing changes until you click “Install”." } },
            { "welcome_next", new[] { "Klicke auf „Weiter“, um fortzufahren.", "Click “Next” to continue." } },
            { "check_title", new[] { "Voraussetzungen", "Requirements" } },
            { "check_sub", new[] { "Das Setup prüft, ob alles passt. Dabei wird nichts geändert.", "The setup checks that everything fits. Nothing is changed." } },
            { "choose_title", new[] { "Installationsart", "Setup type" } },
            { "choose_sub", new[] { "Wie soll IcueAuraBridge eingerichtet werden?", "How should IcueAuraBridge be set up?" } },
            { "quick_desc", new[] { "Übernimmt die passenden Einstellungen für diesen PC.", "Uses the right settings for this PC." } },
            { "customize_desc", new[] { "Mainboard, Grafikkarte, ARGB-LEDs, Übergänge und Symbole selbst wählen.",
                                        "Choose mainboard, graphics card, ARGB LEDs, transitions and icons yourself." } },
            { "customize_sub", new[] { "Wähle, was eingerichtet wird.", "Choose what gets set up." } },
            { "chk_windows", new[] { "Windows", "Windows" } },
            { "chk_icue_missing", new[] { "Nicht gefunden. Die Bridge braucht iCUE 4.", "Not found. The bridge needs iCUE 4." } },
            { "chk_icue5", new[] { "Version {0}. Getestet ist iCUE 4; mit iCUE 5 kann es klappen, ist aber nicht geprüft.",
                                   "Version {0}. Tested with iCUE 4; iCUE 5 may work but hasn't been checked." } },
            { "chk_icue_ok", new[] { "Version {0}, läuft gerade", "Version {0}, running" } },
            { "chk_icue_off", new[] { "Version {0}, läuft gerade nicht", "Version {0}, not running right now" } },
            { "chk_plugin", new[] { "ASUS-Plugin in iCUE", "ASUS plugin in iCUE" } },
            { "chk_plugin_ok", new[] { "Vorhanden. Über dieses Plugin spricht iCUE mit der Bridge.", "Present. iCUE talks to the bridge through this plugin." } },
            { "chk_plugin_missing", new[] { "Fehlt. Installiere iCUE neu oder repariere es, dann ist es wieder da.",
                                            "Missing. Reinstall or repair iCUE to get it back." } },
            { "chk_armoury", new[] { "Armoury Crate", "Armoury Crate" } },
            { "chk_armoury_ok", new[] { "Nicht im Weg", "Not in the way" } },
            { "chk_com_taken", new[] { "Armoury Crate (oder das ASUS-Aura-SDK) ist installiert und belegt denselben Platz in iCUE. Deinstalliere es zuerst über „Apps“.",
                                       "Armoury Crate (or the ASUS Aura SDK) is installed and takes the same spot in iCUE. Uninstall it first under “Apps”." } },
            { "chk_lighting_service", new[] { "Der ASUS-Lichtdienst ist noch installiert. Das geht, aber beide steuern dann dieselben LEDs.",
                                              "The ASUS lighting service is still installed. That works, but both will drive the same LEDs." } },
            { "fix_apps", new[] { "„Apps“ öffnen", "Open “Apps”" } },
            { "chk_board", new[] { "Mainboard", "Mainboard" } },
            { "chk_board_unknown", new[] { "Unbekanntes Mainboard", "Unknown mainboard" } },
            { "chk_board_ok", new[] { "{0}, Aura-Lichtsteuerung gefunden", "{0}, Aura lighting controller found" } },
            { "chk_board_none", new[] { "{0}, keine Aura-Lichtsteuerung gefunden", "{0}, no Aura lighting controller found" } },
            { "chk_gpu", new[] { "Grafikkarte", "Graphics card" } },
            { "chk_gpu_none", new[] { "Keine ASUS-Grafikkarte gefunden", "No ASUS graphics card found" } },
            { "chk_gpu_ok", new[] { "{0}, bekanntes Modell", "{0}, known model" } },
            { "chk_gpu_unlisted", new[] { "{0}, nicht auf der Liste. Lässt sich unter „Anpassen“ auf eigenes Risiko einschalten.",
                                          "{0}, not on the list. You can switch it on under “Customize” at your own risk." } },
            { "blocked_icue", new[] { "Installiere zuerst iCUE 4 und starte diesen Assistenten dann noch einmal.",
                                      "Install iCUE 4 first, then start this setup again." } },
            { "blocked_plugin", new[] { "Ohne das ASUS-Plugin in iCUE kann die Bridge nichts anzeigen.",
                                        "Without iCUE's ASUS plugin the bridge can't show anything." } },
            { "blocked_com", new[] { "Solange Armoury Crate installiert ist, richtet der Assistent nichts ein. Er entfernt fremde Software nicht selbst.",
                                     "While Armoury Crate is installed, the setup won't change anything. It never removes other software itself." } },
            { "blocked_hw", new[] { "Es wurde weder ein Aura-Mainboard noch eine ASUS-Grafikkarte gefunden. Für diesen PC gibt es nichts einzurichten.",
                                    "Neither an Aura mainboard nor an ASUS graphics card was found. There's nothing to set up on this PC." } },

            // what will happen
            { "wh_admin", new[] { "Windows fragt einmal nach Administratorrechten", "Windows asks once for administrator rights" } },
            { "wh_copy", new[] { "Die Bridge kommt nach {0}", "The bridge goes to {0}" } },
            { "wh_register", new[] { "iCUE findet sie dort, wo es sonst das ASUS-SDK sucht", "iCUE finds it where it would look for the ASUS SDK" } },
            { "wh_devices", new[] { "In iCUE erscheinen: {0}", "Showing up in iCUE: {0}" } },
            { "dev_board", new[] { "das Mainboard", "the mainboard" } },
            { "dev_gpu", new[] { "die Grafikkarte", "the graphics card" } },
            { "dev_board_cap", new[] { "Mainboard", "Mainboard" } },
            { "dev_gpu_cap", new[] { "Grafikkarte", "Graphics card" } },
            { "wh_smoothing", new[] { "Schnelle Effekte werden weich überblendet", "Fast effects are blended smoothly" } },
            { "wh_startmenu", new[] { "Ein Eintrag im Startmenü öffnet später dieses Fenster", "A start menu entry opens this window later" } },
            { "wh_desktop", new[] { "Ein Symbol auf dem Desktop öffnet später dieses Fenster", "A desktop icon opens this window later" } },
            { "wh_links_both", new[] { "Symbol auf dem Desktop und Eintrag im Startmenü öffnen später dieses Fenster", "A desktop icon and a start menu entry open this window later" } },
            { "wh_apps", new[] { "Entfernen geht jederzeit über „Apps“", "You can remove it any time under “Apps”" } },
            { "wh_icue_restart", new[] { "iCUE startet kurz neu", "iCUE restarts briefly" } },

            // 2. customize
            { "opt_board", new[] { "Mainboard in iCUE zeigen", "Show the mainboard in iCUE" } },
            { "opt_board_none", new[] { "Keine Aura-Lichtsteuerung gefunden", "No Aura lighting controller found" } },
            { "opt_argb", new[] { "ARGB-Anschluss {0}", "ARGB header {0}" } },
            { "opt_argb_hint", new[] { "LED-Streifen, LED-Zubehör. 0 heißt: in iCUE nicht sichtbar.",
                                       "LED strips, LED accessories. 0 means: hidden in iCUE." } },
            { "opt_gpu", new[] { "Grafikkarte in iCUE zeigen", "Show the graphics card in iCUE" } },
            { "opt_unlisted", new[] { "Auch nicht gelistete Karte versuchen", "Also try a card that isn't listed" } },
            { "opt_unlisted_hint", new[] { "Auf eigenes Risiko. Klappt es, melde das Modell gern, dann kommt es auf die Liste.",
                                           "At your own risk. If it works, please report the model so it can go on the list." } },
            { "opt_smoothing", new[] { "Weiche Übergänge", "Smooth transitions" } },
            { "opt_smoothing_hint", new[] { "Blendet zwischen den rund 25 Bildern pro Sekunde von iCUE weich über.",
                                            "Blends smoothly between the roughly 25 frames per second iCUE sends." } },
            { "opt_startmenu", new[] { "Eintrag im Startmenü", "Start menu entry" } },
            { "opt_desktop", new[] { "Symbol auf dem Desktop", "Desktop icon" } },
            { "btn_apply", new[] { "Übernehmen", "Apply" } },

            // 3. run
            { "working", new[] { "Wird eingerichtet …", "Setting up …" } },
            { "removing", new[] { "Wird entfernt …", "Removing …" } },
            { "working_sub", new[] { "Einen Moment, IcueAuraBridge wird eingerichtet.", "One moment while IcueAuraBridge is set up." } },
            { "removing_sub", new[] { "Einen Moment, IcueAuraBridge wird entfernt.", "One moment while IcueAuraBridge is removed." } },
            { "step_backup", new[] { "Einstellungen sichern", "Back up settings" } },
            { "step_stop_icue", new[] { "iCUE beenden", "Close iCUE" } },
            { "step_copy", new[] { "Dateien kopieren", "Copy files" } },
            { "step_register", new[] { "Bei iCUE anmelden", "Register with iCUE" } },
            { "step_config", new[] { "Einstellungen speichern", "Save settings" } },
            { "step_links", new[] { "Verknüpfungen", "Shortcuts" } },
            { "link_startmenu", new[] { "Startmenü", "Start menu" } },
            { "link_desktop", new[] { "Desktop", "Desktop" } },
            { "step_apps", new[] { "Eintrag unter „Apps“", "Entry under “Apps”" } },
            { "step_start_icue", new[] { "iCUE starten", "Start iCUE" } },
            { "step_start_icue_plain", new[] { "iCUE wieder starten", "Start iCUE again" } },
            { "step_verify", new[] { "Prüfen, ob iCUE die Geräte sieht", "Check that iCUE sees the devices" } },
            { "step_unregister", new[] { "Bei iCUE abmelden", "Unregister from iCUE" } },
            { "step_files", new[] { "Dateien löschen", "Delete files" } },
            { "step_data", new[] { "Einstellungen und Logs löschen", "Delete settings and logs" } },
            { "verify_wait", new[] { "Warte auf iCUE ({0} s)", "Waiting for iCUE ({0} s)" } },
            { "verify_devices", new[] { "Bridge geladen, Geräte werden gesucht ({0} s)", "Bridge loaded, looking for devices ({0} s)" } },
            { "verify_not_loaded", new[] { "iCUE hat die Bridge noch nicht geladen. Öffne iCUE einmal; klappt es dann nicht, melde das Problem.",
                                           "iCUE hasn't loaded the bridge yet. Open iCUE once; if it still doesn't work, report the problem." } },
            { "verify_no_enum", new[] { "Die Bridge ist geladen, aber iCUE hat noch nicht nach Geräten gefragt. Öffne iCUE und schau unter „Geräte“.",
                                        "The bridge is loaded, but iCUE hasn't asked for devices yet. Open iCUE and look under “Devices”." } },
            { "verify_no_devices", new[] { "Die Bridge ist geladen, hat aber kein Gerät gefunden. Melde das Problem gern, das Log hängt schon dran.",
                                           "The bridge is loaded but found no device. Please report the problem, the log is attached." } },
            { "failed", new[] { "Das hat nicht geklappt. Was schon geändert war, bleibt im Journal und lässt sich mit „Entfernen“ zurücknehmen.",
                                "That didn't work. What was already changed is in the journal and can be undone with “Remove”." } },
            { "err_com_taken", new[] { "Eine andere Software (meist Armoury Crate) belegt aura.sdk.1. Bitte zuerst über „Apps“ deinstallieren.",
                                       "Other software (usually Armoury Crate) owns aura.sdk.1. Please uninstall it under “Apps” first." } },

            // 4. done
            { "done_detail", new[] { "Die Geräte erscheinen in iCUE unter „Geräte“ und lassen sich dort wie jedes andere einstellen.",
                                     "The devices show up in iCUE under “Devices” and can be set up there like any other." } },
            { "done_check_title", new[] { "Fast geschafft", "Almost there" } },
            { "done_later", new[] { "Ändern, Reparieren oder Entfernen: „IcueAuraBridge“ im Startmenü oder unter „Apps“.",
                                    "Change, repair or remove: “IcueAuraBridge” in the start menu or under “Apps”." } },

            // 5. maintenance
            { "maint_title", new[] { "IcueAuraBridge ist installiert", "IcueAuraBridge is installed" } },
            { "maint_detail", new[] { "Installierte Version {0}.", "Installed version {0}." } },
            { "maint_ask", new[] { "Was möchtest du tun?", "What would you like to do?" } },
            { "remove_sub", new[] { "IcueAuraBridge wird von diesem PC entfernt.", "IcueAuraBridge will be removed from this PC." } },
            { "maint_legacy", new[] { "Eingerichtet mit dem alten Skript; ein Update bringt den Eintrag unter „Apps“ und im Startmenü.",
                                      "Set up with the old script; an update adds the entries under “Apps” and in the start menu." } },
            { "st_loaded", new[] { "Bridge in iCUE", "Bridge in iCUE" } },
            { "st_loaded_detail", new[] { "Geladen seit {0}", "Loaded since {0}" } },
            { "st_not_loaded", new[] { "Gerade nicht geladen. Öffne iCUE einmal oder nimm „Reparieren“.", "Not loaded right now. Open iCUE once or use “Repair”." } },
            { "st_icue_off", new[] { "iCUE läuft gerade nicht.", "iCUE isn't running right now." } },
            { "st_no_devices", new[] { "Keine Geräte", "No devices" } },
            { "st_no_devices_detail", new[] { "Die Bridge hat beim letzten Start nichts gefunden.", "The bridge found nothing at its last start." } },
            { "change_desc", new[] { "Mainboard, Grafikkarte, ARGB-LEDs und Übergänge einstellen", "Set mainboard, graphics card, ARGB LEDs and transitions" } },
            { "repair_desc", new[] { "Dateien und Anmeldung bei iCUE neu schreiben, Einstellungen bleiben", "Rewrite files and the iCUE registration, settings stay" } },
            { "update_to", new[] { "Auf {0} aktualisieren", "Update to {0}" } },
            { "update_desc", new[] { "Einstellungen bleiben erhalten und werden vorher gesichert", "Settings are kept and backed up first" } },
            { "remove_desc", new[] { "Bridge abmelden und löschen, iCUE läuft danach wie vorher", "Unregister and delete the bridge, iCUE works as before" } },
            { "check_updates", new[] { "Nach Updates suchen", "Check for updates" } },
            { "open_folder", new[] { "Log-Ordner öffnen", "Open log folder" } },
            { "upd_failed", new[] { "Die Update-Suche hat nicht geklappt:\n{0}", "The update check didn't work:\n{0}" } },
            { "upd_norelease", new[] { "Auf GitHub ist noch keine Version veröffentlicht.", "No version has been published on GitHub yet." } },
            { "upd_none", new[] { "Du hast die neueste Version ({0}).", "You have the latest version ({0})." } },
            { "upd_available", new[] { "Version {0} ist da. Jetzt herunterladen und einrichten?", "Version {0} is available. Download and set it up now?" } },
            { "upd_yes", new[] { "Aktualisieren", "Update" } },
            { "upd_no_setup", new[] { "Die neue Version hat keine Setup-Datei auf GitHub.", "The new version has no setup file on GitHub." } },

            // remove
            { "rm_icue", new[] { "iCUE wird kurz beendet", "iCUE closes briefly" } },
            { "rm_register", new[] { "Die Anmeldung bei iCUE und die Einträge unter „Apps“ und im Startmenü werden gelöscht",
                                     "The iCUE registration and the entries under “Apps” and in the start menu are deleted" } },
            { "rm_files", new[] { "Die Programmdateien werden gelöscht", "The program files are deleted" } },
            { "rm_icue_start", new[] { "iCUE startet wieder, ohne ASUS-Geräte", "iCUE starts again, without ASUS devices" } },
            { "delete_settings_hint", new[] { "Löscht auch {0} mit Einstellungen, Logs und Sicherungen.", "Also deletes {0} with settings, logs and backups." } },
            { "removed", new[] { "Entfernt.", "Removed." } },
            { "removed_detail", new[] { "IcueAuraBridge ist weg, iCUE läuft wie vorher.", "IcueAuraBridge is gone, iCUE works as before." } },
            { "removed_kept", new[] { "Deine Einstellungen liegen weiter in {0}; ein neues Setup übernimmt sie.", "Your settings stay in {0}; a new setup picks them up." } },
            { "reboot_note", new[] { "Eine Datei war noch in Benutzung und wird beim nächsten Neustart gelöscht.", "A file was still in use and will be deleted at the next restart." } },
        };
    }
}
