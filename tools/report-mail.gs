// Отчёты и отзывы Игни (plugin/src/KerbIgni.Plugin/FeedbackPage.cs). Три файла вставляются в один проект
// script.google.com подряд: этот, report-form.gs и review-form.gs. Выбрать функцию setupIgni, «Выполнить», дать доступ.
// Не «Начать развертывание»: опубликованный веб-приложением скрипт выполнял бы код с правами автора по запросу любого.
//
// Что делает этот файл:
// 1. присылает письмо с каждым новым отчётом, вместе с логом, на адрес того, кто запустил скрипт;
// 2. защищает таблицы отчётов и отзывов: текст, начинающийся с = + - @, получает в начале «> ». Форму может
//    заполнить кто угодно, и такой текст после выгрузки в CSV Excel принял бы за формулу. Апостроф не годится:
//    Google Таблицы его не хранят, и в выгрузке его не будет.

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

// Меняются только ячейки с присланными ответами: формулы, которые автор сам дописал рядом, остаются формулами.
// Полноширинные знаки Excel в части языков тоже принимает за начало формулы.
function guardRow(e) {
  var range = e.range;
  var titles = range.getSheet().getRange(1, range.getColumn(), 1, range.getNumColumns()).getValues()[0];
  titles.forEach(function (title, column) {
    var sent = e.namedValues[title];
    if (sent && /^[=+\-@\t\r\n＝＋－＠]/.test(sent[0])) {
      range.getCell(1, column + 1).setValue('> ' + sent[0]);
    }
  });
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
  MailApp.sendEmail(Session.getEffectiveUser().getEmail(), 'Igni ' + version + ': отчёт о проблеме', body);
}
