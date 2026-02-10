using CommunityToolkit.Mvvm.Messaging.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models.Domain;

namespace Vision_Client.Common.Messages
{
    public class ModelSelectedMessage : ValueChangedMessage<ProductModel>
    {
        public ModelSelectedMessage(ProductModel value) : base(value)
        {
        }
    }
}
