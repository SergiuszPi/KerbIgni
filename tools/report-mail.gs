// Отчёты и отзывы Игни (plugin/src/KerbIgni.Plugin/FeedbackPage.cs). Три файла вставляются в один проект
// script.google.com подряд: этот, report-form.gs и review-form.gs. Выбрать функцию setupIgni, «Выполнить», дать доступ.
// Не «Начать развертывание»: опубликованный веб-приложением скрипт выполнял бы код с правами автора по запросу любого.
// В уже настроенном проекте код достаточно вставить и сохранить: триггеры берут сохранённое, запускать ничего не нужно.
//
// Что делает этот файл:
// 1. присылает письмо с каждым новым отчётом, вместе с логом, и о каждом новом отзыве на адрес того, кто запустил
//    скрипт;
// 2. защищает таблицы отчётов и отзывов: перед = + - @ в начале ответа, а также после «;», табуляции и перевода
//    строки ставится «> ». Форму может заполнить кто угодно, и такой текст после выгрузки в CSV Excel принял бы за
//    формулу. Апостроф не годится: Google Таблицы его не хранят, и в выгрузке его не будет;
// 3. после каждого нового ответа сортирует вкладку: новые записи сверху.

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
  MailApp.sendEmail(Session.getEffectiveUser().getEmail(), 'Kerb.Igni: новый отзыв', lines.join('\n\n'));
}

// Письмо простым текстом: присланное не должно стать разметкой. Адрес - только свой, из присланного не берётся ничего.
function sendReport(e) {
  var answers = {};
  var body = e.response.getItemResponses().map(function (item) {
    var title = item.getItem().getTitle();
    answers[title] = item.getResponse();
    return title + ': ' + item.getResponse();
  }).join('\n\n');
  var version = String(answers.Version || '').replace(/\s+/g, ' ').slice(0, 40);
  MailApp.sendEmail(Session.getEffectiveUser().getEmail(), 'Kerb.Igni ' + version + ': отчёт о проблеме', body);
}
