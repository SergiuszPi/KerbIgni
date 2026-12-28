// Создаёт Google Форму для «Сообщить о проблеме» (plugin/src/KerbIgni.Plugin/FeedbackPage.cs) и таблицу ответов.
// У отчётов и отзывов таблицы разные, как в Kerb Navigator (решено автором 2026-12-24).
// Как запустить - в начале report-mail.gs. В журнале выполнения будет ссылка с заполненными ответами: из неё
// берутся адрес формы и номера полей. Повторный запуск новую форму не создаёт, а печатает ссылки прежней.

function createReportForm() {
  createForm_('reportForm', 'Kerb.Igni: problem reports', 'reportTable', 'Kerb.Igni: сообщения об ошибках', [
    ['Mod', 'text'], ['Version', 'text'], ['KSP', 'text'], ['Language', 'text'],
    ['Text', 'paragraph'], ['Log', 'paragraph']
  ]);
}

// Порядок полей важен: в ссылке номера идут так же, а значения называют поле.
function createForm_(key, name, tableKey, tableName, fields) {
  var properties = PropertiesService.getScriptProperties();
  var id = properties.getProperty(key);
  var form = id ? FormApp.openById(id) : FormApp.create(name);
  if (!id) {
    // Мод шлёт ответ без входа в Google: ни входа, ни сбора почты.
    form.setCollectEmail(false);
    try { form.setRequireLogin(false); } catch (e) {} // есть только у организаций
    try { form.setPublished(true); } catch (e) {} // новые формы ещё надо опубликовать
    fields.forEach(function (field) {
      var item = field[1] === 'paragraph' ? form.addParagraphTextItem()
        : field[1] === 'score' ? form.addScaleItem().setBounds(1, 5).setRequired(true)
        : form.addTextItem();
      item.setTitle(field[0]);
    });
    properties.setProperty(key, form.getId());
  }

  // Отдельно от создания: прерванный запуск оставил бы форму без таблицы.
  var table = feedbackTable_(tableKey, tableName);
  var linked = null;
  try { linked = form.getDestinationId(); } catch (e) {} // у формы без таблицы бросает
  if (linked !== table.getId()) {
    form.setDestination(FormApp.DestinationType.SPREADSHEET, table.getId());
  }

  var response = form.createResponse();
  form.getItems().forEach(function (item) {
    var scale = item.getType() === FormApp.ItemType.SCALE;
    var typed = scale ? item.asScaleItem()
      : item.getType() === FormApp.ItemType.PARAGRAPH_TEXT ? item.asParagraphTextItem() : item.asTextItem();
    response.withItemResponse(typed.createResponse(scale ? 5 : item.getTitle()));
  });
  Logger.log(name + '\nСсылка с заполненными ответами:\n' + response.toPrefilledUrl()
    + '\nРедактировать форму и смотреть ответы:\n' + form.getEditUrl());
}

// Доступ к таблицам только у автора: ни по ссылке, ни другим людям не открывать.
function feedbackTable_(key, name) {
  var properties = PropertiesService.getScriptProperties();
  var id = properties.getProperty(key);
  if (id) {
    return SpreadsheetApp.openById(id);
  }
  var table = SpreadsheetApp.create(name);
  properties.setProperty(key, table.getId());
  return table;
}
