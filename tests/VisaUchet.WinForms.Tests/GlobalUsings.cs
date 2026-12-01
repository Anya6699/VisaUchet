global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.Windows.Forms;
global using VisaUchet.Application;
global using VisaUchet.Domain;
global using VisaUchet.Infrastructure;
global using VisaUchet.Tests;
global using VisaUchet.WinForms;
global using Xunit;

// Forms share the static message sink, so the UI tests run one after another
[assembly: CollectionBehavior(DisableTestParallelization = true)]
