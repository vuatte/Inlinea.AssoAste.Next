(function (global, factory) {
    if (typeof (jQuery) !== "function") {
        throw "'JQuery' undefined"
    }
    global.TableAccordion = factory();
}(window, function () {
    function _ResponsiveCellHeaders(elmID) {
        try {
            var THarray = [];
            var table = document.getElementById(elmID);
            if (!table) {
                console.log('TableAccordion: Table ' + elmID + ' not found.')
            }
            var ths = table.getElementsByTagName("th");
            for (var i = 0; i < ths.length; i++) {
                var headingText = ths[i].innerHTML;
                THarray.push(headingText);
            }
            var styleElm = document.createElement("style"),
                styleSheet;
            document.head.appendChild(styleElm);
            styleSheet = styleElm.sheet;
            for (var i = 0; i < THarray.length; i++) {
                styleSheet.insertRule(
                    "#" +
                    elmID +
                    " td:nth-child(" +
                    (i + 1) +
                    ')::before {content:"' +
                    THarray[i] +
                    ' ";}',
                    styleSheet.cssRules.length
                );
            }
        } catch (e) {
            console.log("ResponsiveCellHeaders(): " + e);
        }
    }
    function _AddTableARIA() {
        try {
            var allTables = document.querySelectorAll(".table-accordion");
            for (var i = 0; i < allTables.length; i++) {
                allTables[i].setAttribute("role", "table");
            }
            var allRowGroups = document.querySelectorAll("thead, tbody, tfoot");
            for (var i = 0; i < allRowGroups.length; i++) {
                allRowGroups[i].setAttribute("role", "rowgroup");
            }
            var allRows = document.querySelectorAll("tr");
            for (var i = 0; i < allRows.length; i++) {
                allRows[i].setAttribute("role", "row");
            }
            var allCells = document.querySelectorAll("td");
            for (var i = 0; i < allCells.length; i++) {
                allCells[i].setAttribute("role", "cell");
            }
            var allHeaders = document.querySelectorAll("th");
            for (var i = 0; i < allHeaders.length; i++) {
                allHeaders[i].setAttribute("role", "columnheader");
            }
            // this accounts for scoped row headers
            var allRowHeaders = document.querySelectorAll("th[scope=row]");
            for (var i = 0; i < allRowHeaders.length; i++) {
                allRowHeaders[i].setAttribute("role", "rowheader");
            }
            // caption role not needed as it is not a real role and
            // browsers do not dump their own role with display block
        } catch (e) {
            console.log("AddTableARIA(): " + e);
        }
    }
    function _toggle() {
        const row = this.window.event.target.closest("tr");

        row.classList.toggle("row-active");

        const isActive = row.classList.contains("row-active");

        if (isActive) {
            const activeColumns = row.querySelectorAll("td:not(:first-child)");
            activeColumns.forEach(function (col) {
                col.setAttribute("aria-hidden", "false");
            });
        } else {
            const activeColumns = row.querySelectorAll(`td[aria-hidden="false"]`);
            activeColumns.forEach(function (col) {
                col.setAttribute("aria-hidden", "true");
            });
        }
    }
    function _handleResize() {
        const isMobileMode = window.matchMedia("screen and (max-width: 991px)");
        const inactiveColumns = document.querySelectorAll(
            "tbody > tr > td:not(:first-child)"
        );

        inactiveColumns.forEach(function (col) {
            col.setAttribute("aria-hidden", isMobileMode.matches.toString());
        });
    }   
    return {
        init: (...tablei_ds) => {
            for (let id of tablei_ds) {
                _ResponsiveCellHeaders(id);
            }
            _AddTableARIA();
            window.addEventListener("resize", _handleResize);
            _handleResize()
        },
        addTable: (id) => {
            _ResponsiveCellHeaders(id);
        },
        toggle: () => {
            _toggle();
        }
    };
}));




