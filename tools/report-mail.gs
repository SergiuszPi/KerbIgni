// Отчёты и отзывы Игни (plugin/src/KerbIgni.Plugin/FeedbackPage.cs). Три файла вставляются в один проект
// script.google.com подряд: этот, report-form.gs и review-form.gs. Выбрать функцию setupIgni, «Выполнить», дать доступ.
// Не «Начать развертывание»: опубликованный веб-приложением скрипт выполнял бы код с правами автора по запросу любого.
// Формы отзывов для страницы мода - четвёртый файл, site-review-forms.gs, запускается отдельно.
// В уже настроенном проекте код достаточно вставить и сохранить: триггеры берут сохранённое, запускать ничего не нужно.
//
// Что делает этот файл:
// 1. присылает письмо с каждым новым отчётом, вместе с логом, и о каждом новом отзыве на адрес того, кто запустил
//    скрипт;
// 2. защищает таблицы отчётов и отзывов: перед = + - @ в начале ответа, а также после «;», табуляции и перевода
//    строки ставится «> ». Форму может заполнить кто угодно, и такой текст после выгрузки в CSV Excel принял бы за
//    формулу. Апостроф не годится: Google Таблицы его не хранят, и в выгрузке его не будет;
// 3. после каждого нового ответа сортирует вкладку: новые записи сверху;
// 4. при наплыве перестаёт слать письма: ответы остаются в таблице, а лимит почты Google не кончается.

// 2026-12-30: письмо уходило на каждый ответ, а форму может заполнить кто угодно. У обычного аккаунта Google 100
// писем в день, и они общие со скриптами других модов: Kerb.Navigator берёт до 42, Игни и Relic - до 26 каждый.
// Отчёты и отзывы считаются раздельно, чтобы спам в одной форме не глушил письма о другой.
var MAIL_PER_HOUR = 5;
var MAIL_PER_DAY = 12;
var HOUR = 60 * 60 * 1000;
var DAY = 24 * HOUR;

// Всё разом: формы, таблицы, письма. Повторный запуск вторых форм и триггеров не создаёт.
function setupIgni() {
  createReportForm();
  createReviewForm();
  setupReportMail();
}

function setupReportMail() {
  var properties = PropertiesService.getScriptProperties();
  var formId = properties.getProperty('reportForm');
  var tableIds = [properties.getProperty('reportTable'), properties.getProperty('reviewTable')];
  if (!formId || !tableIds[0] || !tableIds[1]) {
    throw new Error('Форм ещё нет: выполните setupIgni');
  }
  ScriptApp.getProjectTriggers().forEach(function (trigger) {
    var handler = trigger.getHandlerFunction();
    if (handler === 'sendReport' || handler === 'guardRow') {
      ScriptApp.deleteTrigger(trigger);
    }
  });
  ScriptApp.newTrigger('sendReport').forForm(FormApp.openById(formId)).onFormSubmit().create();
  Logger.log('Отчёты будут приходить на ' + Session.getEffectiveUser().getEmail());

  tableIds.forEach(function (id) {
    var table = SpreadsheetApp.openById(id);
    ScriptApp.newTrigger('guardRow').forSpreadsheet(table).onFormSubmit().create();
    Logger.log('Защита от формул включена в таблице «' + table.getName() + '»: ' + table.getUrl());
  });
}

// Всё, что Excel может принять за начало ячейки: начало ответа и каждое место после «;» (так он делит CSV при
// русских и польских настройках), табуляции и перевода строки. Пробелы и кавычки перед знаком не спасают.
// \uFF1D и соседние - те же знаки в полной ширине, их набирает японская раскладка.
// 2026-12-25: раньше смотрели только на начало ответа, и «привет;=1+1» проходил.
var FORMULA_START = /(^|[;\t\r\n])(?=[ \u00a0\u3000"']*[=+\-@\uFF1D\uFF0B\uFF0D\uFF20])/g;

// Больше в ячейку не входит: setValue бросил бы ошибку, и присланное осталось бы без защиты.
var CELL_LIMIT = 50000;

// Запускается на каждый новый ответ в таблице отчётов или отзывов. Меняются только столбцы с присланными
// ответами: формулы, которые автор сам дописал рядом, остаются формулами.
// Просматриваются все строки вкладки, а не строка из события: после сортировки номер строки другой, и при двух
// ответах подряд «> » попал бы в чужую, а формула осталась бы.
function guardRow(e) {
  var sheet = e.range.getSheet();
  var titles = sheet.getRange(1, 1, 1, sheet.getLastColumn()).getValues()[0];
  // Два ответа подряд запускают два триггера: без очереди один сортировал бы строки, пока другой в них пишет.
  var lock = LockService.getScriptLock();
  lock.waitLock(30000);
  try {
    var data = sheet.getRange(2, 1, sheet.getLastRow() - 1, titles.length);
    var values = data.getValues();
    var formulas = data.getFormulas();
    titles.forEach(function (title, column) {
      if (!e.namedValues[title]) {
        return;
      }
      values.forEach(function (row, index) {
        var cell = formulas[index][column] || row[column];
        var safe = typeof cell === 'string' ? cell.replace(FORMULA_START, '$1> ') : cell;
        if (safe !== cell) {
          sheet.getRange(index + 2, column + 1).setValue(safe.slice(0, CELL_LIMIT));
        }
      });
    });
    // Новые записи сверху (просьба автора, 2026-12-25). Первый столбец - отметка времени.
    try {
      data.sort({ column: 1, ascending: false });
    } catch (error) {
      console.error('Не отсортировалось: ' + error);
    }
    SpreadsheetApp.flush();
  } finally {
    lock.releaseLock();
  }

  // Письмо об отзыве шлёт этот же триггер: новый пришлось бы создавать запуском setupReportMail, а так код
  // достаточно вставить и сохранить (2026-12-25). Отчёты сюда не попадают: о них пишет sendReport.
  if (sheet.getParent().getId() !== PropertiesService.getScriptProperties().getProperty('reviewTable')) {
    return;
  }
  var lines = titles.filter(function (title) { return e.namedValues[title]; }).map(function (title) {
    return title + ': ' + e.namedValues[title][0];
  });
  sendLimited('reviews', 'Kerb.Igni: новый отзыв', lines.join('\n\n'));
}

// Письмо простым текстом: присланное не должно стать разметкой. Адрес - только свой, из присланного не берётся ничего.
function sendReport(e) {
  var answers = {};
  var body = e.response.getItemResponses().map(function (item) {
    var title = item.getItem().getTitle();
    answers[title] = item.getResponse();
    return title + ': ' + item.getResponse();
  }).join('\n\n');
  // 2026-12-30: версию присылает кто угодно, и до 40 знаков своего текста хватало на поддельное предупреждение в
  // теме. Из неё берутся только цифры с точками; присланное как есть остаётся в тексте письма.
  var version = /^\d{1,3}(\.\d{1,3}){1,3}/.exec(answers.Version || '');
  sendLimited('reports', 'Kerb.Igni' + (version ? ' ' + version[0] : '') + ': отчёт о проблеме', body);
}

// Письмо в пределах часового и суточного счёта; сверх них - одно предупреждение в сутки, дальше тишина.
// Замок не тот, что в guardRow: долгая сортировка большой таблицы не должна задерживать письмо об отчёте.
function sendLimited(kind, subject, body) {
  var lock = LockService.getUserLock();
  lock.waitLock(30000);
  try {
    var store = PropertiesService.getScriptProperties();
    var state = JSON.parse(store.getProperty('mail_' + kind) || '{"sent":[],"warned":0}');
    var now = Date.now();
    state.sent = state.sent.filter(function (time) { return now - time < DAY; });
    var lastHour = state.sent.filter(function (time) { return now - time < HOUR; }).length;
    var address = Session.getEffectiveUser().getEmail();
    if (lastHour < MAIL_PER_HOUR && state.sent.length < MAIL_PER_DAY) {
      MailApp.sendEmail(address, subject, body);
      state.sent.push(now);
    } else if (now - state.warned >= DAY) {
      var what = kind === 'reports' ? 'отчётов' : 'отзывов';
      MailApp.sendEmail(address, 'Kerb.Igni: слишком много ' + what + ', похоже на спам',
        'Больше ' + MAIL_PER_HOUR + ' в час или ' + MAIL_PER_DAY + ' в сутки: письма о них приостановлены. ' +
        'Ответы никуда не делись, смотрите таблицу. Если это спам, закройте приём ответов в форме.');
      state.warned = now;
    } else {
      return;
    }
    store.setProperty('mail_' + kind, JSON.stringify(state));
  } finally {
    lock.releaseLock();
  }
}
