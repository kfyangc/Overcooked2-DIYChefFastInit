namespace ChefSteamProbe
{
    internal enum TextKey
    {
        Host, Guest, WaitingRoom, Paused, NoPeer, Direct, Relay, Unknown, Queue, Error, Send, Receive,
        Idle, Handshake, Moving, Waiting, Verified, Timeout, Corrupt, Failed, Hide, Sweep, Publish, HostDelay
    }

    // The lab DLL runs without loading the main plugin.
    internal static class I18n
    {
        static string[] labels;
        internal static SupportedLanguages Language { get; private set; }

        internal static bool Refresh()
        {
            SupportedLanguages current;
            try { current = Localization.GetLanguage(); }
            catch { current = SupportedLanguages.English; }
            if (labels != null && Language == current) return false;
            labels = Table(current).Split('|');
            Language = current;
            return true;
        }

        internal static string Get(TextKey key) { return labels[(int)key]; }

        internal static string Get(Phase phase)
        {
            return labels[(int)TextKey.Idle + (int)phase];
        }

        static string Table(SupportedLanguages language)
        {
            switch (language)
            {
                default:
                    return "Host|Guest|Waiting for lobby|Probe paused|No other probe|Direct|Relay|Unknown|Queue|Error|Send|Receive|Idle|Handshake|Transferring|Awaiting ACK|Verified|Timeout|Corrupt|Failed|Hide|Sweep|Publish|To host";
                case SupportedLanguages.Chinese:
                    return "房主|客机|等待加入房间|探针已暂停|尚未发现其他探针|直连|中继|未确认|队列|错误|发送|接收|空闲|握手中|传输中|等待回执|校验通过|超时|校验失败|发送失败|隐藏|全测|发布|到房主单程";
                case SupportedLanguages.ChineseTraditional:
                    return "房主|客機|等待加入房間|探針已暫停|尚未發現其他探針|直連|中繼|未確認|佇列|錯誤|傳送|接收|閒置|交握中|傳輸中|等待回覆|驗證通過|逾時|驗證失敗|傳送失敗|隱藏|全測|發佈|到房主單程";
                case SupportedLanguages.Japanese:
                    return "ホスト|ゲスト|ロビー待機中|計測停止|他の端末を検索中|直接|中継|未確認|待ち|エラー|送信|受信|待機|接続中|転送中|応答待ち|検証済み|時間切れ|検証失敗|送信失敗|非表示|全テスト|更新|ホストへ";
                case SupportedLanguages.Korean:
                    return "방장|참가자|로비 대기 중|측정 중지|다른 참가자 검색 중|직접|중계|미확인|대기열|오류|송신|수신|대기|연결 중|전송 중|응답 대기|검증 성공|시간 초과|검증 실패|송신 실패|숨김|전체 검사|갱신|방장까지";
                case SupportedLanguages.French:
                    return "Hôte|Invité|En attente du salon|Sonde en pause|Aucune autre sonde|Direct|Relais|Inconnu|File|Erreur|Envoi|Réception|Repos|Connexion|Transfert|Attente ACK|Vérifié|Délai dépassé|Corrompu|Échec|Masquer|Série|Publier|Vers l’hôte";
                case SupportedLanguages.Italian:
                    return "Host|Ospite|Attesa lobby|Sonda in pausa|Nessun’altra sonda|Diretto|Relay|Ignoto|Coda|Errore|Invio|Ricezione|Inattivo|Connessione|In corso|Attesa ACK|Verificato|Tempo scaduto|Corrotto|Errore|Nascondi|Serie|Pubblica|Verso host";
                case SupportedLanguages.German:
                    return "Host|Gast|Warte auf Lobby|Test pausiert|Keine weitere Sonde|Direkt|Relay|Unbekannt|Puffer|Fehler|Senden|Empfang|Inaktiv|Verbindung|Übertragung|Warte auf ACK|Geprüft|Zeitüberschreitung|Beschädigt|Fehler|Ausblenden|Reihe|Melden|Zum Host";
                case SupportedLanguages.Spanish:
                    return "Anfitrión|Invitado|Esperando sala|Prueba en pausa|Sin otras sondas|Directo|Relé|Sin confirmar|Cola|Error|Envío|Recepción|Inactivo|Conectando|En curso|Espera de ACK|Verificado|Tiempo agotado|Datos dañados|Fallo|Ocultar|Serie|Publicar|Al anfitrión";
                case SupportedLanguages.Russian:
                    return "Хост|Гость|Ожидание лобби|Тест на паузе|Нет других участников теста|Напрямую|Ретранслятор|Неизвестно|Очередь|Ошибка|Передача|Приём|Ожидание|Соединение|В процессе|Ждём ответ|Проверено|Тайм-аут|Ошибка данных|Сбой|Скрыть|Серия|Обновить|До хоста";
                case SupportedLanguages.Polish:
                    return "Host|Gość|Czekam na lobby|Test wstrzymany|Brak innych sond|Bezpośrednio|Przekaźnik|Nieznane|Kolejka|Błąd|Wysyłanie|Odbiór|Bezczynny|Łączenie|Przesyłanie|Czekam na ACK|Sprawdzono|Limit czasu|Błąd danych|Błąd|Ukryj|Seria|Ogłoś|Do hosta";
                case SupportedLanguages.Brazilian:
                    return "Anfitrião|Convidado|Aguardando sala|Teste pausado|Nenhuma outra sonda|Direto|Retransmissão|Desconhecido|Fila|Erro|Envio|Recepção|Inativo|Conectando|Transferindo|Aguarda ACK|Verificado|Tempo esgotado|Corrompido|Falha|Ocultar|Série|Publicar|Até o anfitrião";
            }
        }
    }
}
