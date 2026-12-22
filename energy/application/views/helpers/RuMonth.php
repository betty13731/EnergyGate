 <?php

class Zend_View_Helper_RuMonth extends Zend_View_Helper_Abstract
{
    protected $_ruMonth;

    public function ruMonth($num_mon)
    {
            $rumonth = array('Январь','Февраль','Март','Апрель','Май','Июнь','Июль','Август','Сентябрь','Октябрь','Ноябрь','Декабрь');
            $this->_ruMonth = $rumonth[(int)($num_mon-1)];

        return $this->_ruMonth;
    }
}