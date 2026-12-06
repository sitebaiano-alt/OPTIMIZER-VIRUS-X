namespace NexusSupply;

// ───────── TRADUÇÕES COMPLETAS (PT-BR / EN / ES) ─────────
internal static class I18n
{
    private static string currentLang = "pt-BR";

    public static void SetLang(string lang)
    {
        if (!string.IsNullOrWhiteSpace(lang)) currentLang = lang;
    }

    public static string T(string key) => T(key, currentLang);

    public static string T(string key, string lang)
    {
        if (Table.TryGetValue(key, out var byLang))
        {
            if (byLang.TryGetValue(lang, out var s)) return s;
            if (byLang.TryGetValue("pt-BR", out var fb)) return fb;
        }
        return key;
    }

    private static readonly Dictionary<string, Dictionary<string, string>> Table = new()
    {
        // Navegação (sidebar)
        ["nav.home"]     = new() { ["pt-BR"] = "Início",          ["en"] = "Home",            ["es"] = "Inicio" },
        ["nav.clean"]    = new() { ["pt-BR"] = "Limpeza",         ["en"] = "Cleanup",         ["es"] = "Limpieza" },
        ["nav.fivem"]    = new() { ["pt-BR"] = "FiveM",           ["en"] = "FiveM",           ["es"] = "FiveM" },
        ["nav.opt"]      = new() { ["pt-BR"] = "Otimização",      ["en"] = "Optimization",    ["es"] = "Optimización" },
        ["nav.tweaks"]   = new() { ["pt-BR"] = "Tweaks",          ["en"] = "Tweaks",          ["es"] = "Tweaks" },
        ["nav.diag"]     = new() { ["pt-BR"] = "Diagnóstico",     ["en"] = "Diagnostics",     ["es"] = "Diagnóstico" },
        ["nav.hardware"] = new() { ["pt-BR"] = "Hardware",        ["en"] = "Hardware",        ["es"] = "Hardware" },
        ["nav.monitor"]  = new() { ["pt-BR"] = "Monitor",         ["en"] = "Monitor",         ["es"] = "Monitor" },
        ["nav.backup"]   = new() { ["pt-BR"] = "Restaurar",       ["en"] = "Restore",         ["es"] = "Restaurar" },
        ["nav.logs"]     = new() { ["pt-BR"] = "Logs",            ["en"] = "Logs",            ["es"] = "Registros" },
        ["nav.settings"] = new() { ["pt-BR"] = "Personalização",  ["en"] = "Customization",   ["es"] = "Personalización" },
        ["nav.about"]    = new() { ["pt-BR"] = "Sobre",           ["en"] = "About",           ["es"] = "Acerca" },

        // Subtítulos dos banners
        ["home.sub"]     = new() { ["pt-BR"] = "Painel central, telemetria em tempo real e ações rápidas", ["en"] = "Central dashboard, real-time telemetry and quick actions", ["es"] = "Panel central, telemetría en tiempo real y acciones rápidas" },
        ["clean.sub"]    = new() { ["pt-BR"] = "Remova arquivos temporários, caches e lixo do sistema com segurança", ["en"] = "Safely remove temp files, caches and system junk", ["es"] = "Elimina archivos temporales, cachés y basura del sistema de forma segura" },
        ["fivem.sub"]    = new() { ["pt-BR"] = "Limpeza de cache, diagnóstico SSD/HDD e presets otimizados", ["en"] = "Cache cleanup, SSD/HDD diagnostics and optimized presets", ["es"] = "Limpieza de caché, diagnóstico SSD/HDD y presets optimizados" },
        ["opt.sub"]      = new() { ["pt-BR"] = "Manutenção não-destrutiva, serviços seguros, inicialização e SFC/DISM", ["en"] = "Non-destructive maintenance, safe services, startup and SFC/DISM", ["es"] = "Mantenimiento no destructivo, servicios seguros, inicio y SFC/DISM" },
        ["tweaks.sub"]   = new() { ["pt-BR"] = "Privacidade, desempenho, latência, FPS Boost e processos reversíveis", ["en"] = "Privacy, performance, latency, FPS Boost and reversible processes", ["es"] = "Privacidad, rendimiento, latencia, FPS Boost y procesos reversibles" },
        ["diag.sub"]     = new() { ["pt-BR"] = "Análise de saúde do sistema, recomendações e benchmark real", ["en"] = "System health check, recommendations and real benchmark", ["es"] = "Análisis de salud del sistema, recomendaciones y benchmark real" },
        ["hardware.sub"] = new() { ["pt-BR"] = "Inventário completo de CPU, GPU, memória, placa e discos", ["en"] = "Complete inventory of CPU, GPU, memory, motherboard and drives", ["es"] = "Inventario completo de CPU, GPU, memoria, placa y discos" },
        ["monitor.sub"]  = new() { ["pt-BR"] = "Uso de recursos em tempo real e processos ativos", ["en"] = "Real-time resource usage and active processes", ["es"] = "Uso de recursos en tiempo real y procesos activos" },
        ["backup.sub"]   = new() { ["pt-BR"] = "Ponto de restauração, histórico de Undo e reversão segura", ["en"] = "Restore point, Undo history and safe rollback", ["es"] = "Punto de restauración, historial de Undo y reversión segura" },
        ["logs.sub"]     = new() { ["pt-BR"] = "Registro de operações, áudio do sistema e relatórios", ["en"] = "Operations log, system audio feedback and reports", ["es"] = "Registro de operaciones, sonido del sistema e informes" },
        ["settings.sub"] = new() { ["pt-BR"] = "Cor, idioma, escala do painel, fontes, transparência e efeitos", ["en"] = "Accent color, language, panel scale, fonts, opacity and effects", ["es"] = "Color, idioma, escala del panel, fuentes, opacidad y efectos" },
        ["about.sub"]    = new() { ["pt-BR"] = "Versão, arquitetura, Discord e diagnóstico de arquivos", ["en"] = "Version, architecture, Discord and file diagnostics", ["es"] = "Versión, arquitectura, Discord y diagnóstico de archivos" },

        // Toasts e Estados do Modal
        ["toast.loading"]    = new() { ["pt-BR"] = "CARREGANDO",  ["en"] = "LOADING",    ["es"] = "CARGANDO" },
        ["toast.processing"] = new() { ["pt-BR"] = "PROCESSANDO", ["en"] = "PROCESSING", ["es"] = "PROCESANDO" },
        ["toast.success"]    = new() { ["pt-BR"] = "SUCESSO",     ["en"] = "SUCCESS",    ["es"] = "ÉXITO" },
        ["toast.complete"]   = new() { ["pt-BR"] = "CONCLUÍDO",   ["en"] = "COMPLETED",  ["es"] = "COMPLETADO" },
        ["toast.info"]       = new() { ["pt-BR"] = "INFO",        ["en"] = "INFO",       ["es"] = "INFO" },
        ["toast.warn"]       = new() { ["pt-BR"] = "AVISO",       ["en"] = "WARNING",    ["es"] = "AVISO" },
        ["toast.cancel"]     = new() { ["pt-BR"] = "CANCELADO",   ["en"] = "CANCELLED",  ["es"] = "CANCELADO" },

        // Busca e Topo
        ["search.ph"]     = new() { ["pt-BR"] = "Buscar ferramentas, tweaks, serviços, páginas… (Ctrl+F)", ["en"] = "Search tools, tweaks, services, pages… (Ctrl+F)", ["es"] = "Buscar herramientas, tweaks, servicios, páginas… (Ctrl+F)" },
        ["search.empty"]  = new() { ["pt-BR"] = "Nenhum item encontrado para essa busca.", ["en"] = "No items matched your search.", ["es"] = "No se encontraron elementos para esta búsqueda." },
        ["status.online"] = new() { ["pt-BR"] = "SISTEMA ONLINE", ["en"] = "SYSTEM ONLINE", ["es"] = "SISTEMA EN LÍNEA" },
        ["status.busy"]   = new() { ["pt-BR"] = "PROCESSANDO",    ["en"] = "PROCESSING",    ["es"] = "PROCESANDO" },
        ["admin.yes"]     = new() { ["pt-BR"] = "ADMIN ATIVO",    ["en"] = "ADMIN ACTIVE",  ["es"] = "ADMIN ACTIVO" },
        ["admin.no"]      = new() { ["pt-BR"] = "MODO PADRÃO",    ["en"] = "STANDARD MODE", ["es"] = "MODO ESTÁNDAR" },
        ["admin.restart"] = new() { ["pt-BR"] = "Reiniciar como Administrador", ["en"] = "Restart as Administrator", ["es"] = "Reiniciar como Administrador" },

        // Comum / Ações
        ["run"]           = new() { ["pt-BR"] = "EXECUTAR",   ["en"] = "RUN",        ["es"] = "EJECUTAR" },
        ["restore"]       = new() { ["pt-BR"] = "RESTAURAR",  ["en"] = "RESTORE",    ["es"] = "RESTAURAR" },
        ["save"]          = new() { ["pt-BR"] = "SALVAR",     ["en"] = "SAVE",       ["es"] = "GUARDAR" },
        ["cancel"]        = new() { ["pt-BR"] = "CANCELAR",   ["en"] = "CANCEL",     ["es"] = "CANCELAR" },
        ["apply"]         = new() { ["pt-BR"] = "APLICAR",    ["en"] = "APPLY",      ["es"] = "APLICAR" },
        ["wait"]          = new() { ["pt-BR"] = "Aguarde…",   ["en"] = "Please wait…", ["es"] = "Espere…" },
        ["done.banner"]   = new() { ["pt-BR"] = "CONCLUÍDO - OPERAÇÃO FINALIZADA", ["en"] = "COMPLETED - OPERATION FINISHED", ["es"] = "COMPLETADO - OPERACIÓN FINALIZADA" },
        ["undo.empty"]    = new() { ["pt-BR"] = "Nenhuma alteração salva para desfazer.", ["en"] = "No saved changes to undo.", ["es"] = "No hay cambios guardados para deshacer." },
        ["undo.restored"] = new() { ["pt-BR"] = "Ajustes restaurados com sucesso.", ["en"] = "Settings restored successfully.", ["es"] = "Ajustes restaurados con éxito." },

        // Sub-abas de Tweaks
        ["tw.rec"]        = new() { ["pt-BR"] = "Recomendadas", ["en"] = "Recommended", ["es"] = "Recomendadas" },
        ["tw.win"]        = new() { ["pt-BR"] = "Windows",      ["en"] = "Windows",     ["es"] = "Windows" },
        ["tw.perf"]       = new() { ["pt-BR"] = "Desempenho",   ["en"] = "Performance", ["es"] = "Rendimiento" },
        ["tw.lat"]        = new() { ["pt-BR"] = "Latência",     ["en"] = "Latency",     ["es"] = "Latencia" },
        ["tw.low"]        = new() { ["pt-BR"] = "PC Fraco",     ["en"] = "Low-End PC",  ["es"] = "PC Gama Baja" },
        ["tw.fps"]        = new() { ["pt-BR"] = "FPS Boost",    ["en"] = "FPS Boost",   ["es"] = "FPS Boost" },
        ["tw.proc"]       = new() { ["pt-BR"] = "Processos",    ["en"] = "Processes",   ["es"] = "Procesos" },

        // Configurações
        ["set.accent"]    = new() { ["pt-BR"] = "COR DE DESTAQUE", ["en"] = "ACCENT COLOR", ["es"] = "COLOR DE ACENTO" },
        ["set.lang"]      = new() { ["pt-BR"] = "IDIOMA DO PAINEL", ["en"] = "INTERFACE LANGUAGE", ["es"] = "IDIOMA DEL PANEL" },
        ["set.panel"]     = new() { ["pt-BR"] = "TAMANHO DO PAINEL", ["en"] = "PANEL SCALE", ["es"] = "TAMAÑO DEL PANEL" },
        ["set.font"]      = new() { ["pt-BR"] = "TAMANHO DAS FONTES", ["en"] = "FONT SCALE", ["es"] = "TAMAÑO DE FUENTES" },
        ["set.opacity"]   = new() { ["pt-BR"] = "OPACIDADE DOS CARTÕES", ["en"] = "CARD OPACITY", ["es"] = "OPACIDAD DE TARJETAS" },
        ["set.glow"]      = new() { ["pt-BR"] = "INTENSIDADE DE ILUMINAÇÃO", ["en"] = "GLOW INTENSITY", ["es"] = "INTENSIDAD DE BRILLO" },
        ["set.fx"]        = new() { ["pt-BR"] = "EFEITOS VISUAIS & ÁUDIO", ["en"] = "VISUAL EFFECTS & AUDIO", ["es"] = "EFECTOS VISUALES Y AUDIO" },
    };
}
